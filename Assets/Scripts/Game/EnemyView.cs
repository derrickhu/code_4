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
        float _dieTimer;
        Vector3 _dieVel;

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
            _animSeed = unit.Id * 1.37f;

            var sg = gameObject.AddComponent<SortingGroup>();
            sg.sortingOrder = unit.IsBoss ? 95 : 85 + (unit.Id % 10);

            _baseScale = unit.IsBoss ? 1.52f : (unit.IsElite ? 1.18f : (unit.Type == EnemyArchetype.Wolf ? 0.96f : 0.98f));

            // 脚底阴影
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(transform, false);
            _shadow = sh.transform;
            var shSr = sh.AddComponent<SpriteRenderer>();
            shSr.sprite = ArtLib.ShadowOval;
            shSr.sortingOrder = -5;
            _shadow.localScale = new Vector3(unit.IsBoss ? 2.65f : 1.30f, unit.IsBoss ? 0.95f : 0.56f, 1f);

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
                BuildMiniHpBar(unit.IsElite ? 2.15f : 1.66f, unit.IsElite ? 1.25f : 0.96f);
            }
            else
            {
                var tg = new GameObject("BossTelegraph");
                tg.transform.SetParent(transform.parent, false);
                tg.transform.localPosition = new Vector3(BattleSim.HeroX, transform.localPosition.y + 0.05f, 0f);
                _telegraphRing = tg.AddComponent<SpriteRenderer>();
                _telegraphRing.sprite = ArtLib.CircleRing;
                _telegraphRing.color = new Color(1f, 0.16f, 0.16f, 0f);
                _telegraphRing.sortingOrder = 40;
                tg.transform.localScale = new Vector3(2.8f, 0.85f, 1f);
            }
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

            // 4. 后臂（挂在躯干下，层级按怪型微调：弓手拉弦手在胸前，其余在身侧后）
            if (parts.TryGetValue("arm_back", out var ab))
            {
                _armBackRelRest = new Vector3(ab.RestOffset.x - torsoSpec.RestOffset.x, ab.RestOffset.y - torsoSpec.RestOffset.y, 0f);
                int abOrder = Archetype == EnemyArchetype.Archer ? 5 : (Archetype == EnemyArchetype.Knight ? 4 : -1);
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
            float yOff = IsBoss ? 1.45f : (Archetype == EnemyArchetype.Archer ? 0.98f : 0.82f);
            float xOff = IsBoss ? -0.95f : (Archetype == EnemyArchetype.Archer ? -0.62f : -0.45f);
            return transform.localPosition + new Vector3(xOff, yOff, 0f);
        }

        public void TriggerHit(bool isCrit)
        {
            _flashTimer = isCrit ? 0.10f : 0.07f;
            _squashTimer = isCrit ? 0.20f : 0.16f;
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

        public void TriggerTelegraph(float duration)
        {
            _telegraphing = true;
            _telegraphDur = Mathf.Max(0.2f, duration);
            _telegraphElapsed = 0f;
        }

        public void StopTelegraph()
        {
            _telegraphing = false;
            if (_telegraphRing != null)
                _telegraphRing.color = new Color(1f, 0.16f, 0.16f, 0f);
            // Boss 重砸爆发瞬间立即切入双拳暴砸下落帧！
            if (IsBoss)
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
            _dieVel = new Vector3(IsBoss ? 1.4f : Random.Range(5.2f, 8.2f), IsBoss ? 2.8f : Random.Range(4.8f, 7.2f), 0f);
            _mat.SetColor(PropFlashColor, new Color(1f, 0.45f, 0.25f, 1f));
            _mat.SetFloat(PropFlashAmount, 0.78f);
        }

        public bool TickView(EnemyUnit unit, float dt, float groundY)
        {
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

            // 平滑跟随 Sim 坐标，并计算真实行走速度驱动步伐频率！
            var pos = transform.localPosition;
            float prevX = pos.x;
            pos.x = Mathf.Lerp(pos.x, unit.X, Mathf.Clamp01(dt * 15f));
            pos.y = groundY;
            transform.localPosition = pos;

            float moveSpeed = dt > 0.0001f ? Mathf.Abs(pos.x - prevX) / dt : 0f;
            bool isMoving = moveSpeed > 0.14f && !unit.IsDummy;
            _walkBlend = Mathf.MoveTowards(_walkBlend, isMoving ? 1f : 0f, dt * 11f);
            float cycleRate = Archetype == EnemyArchetype.Wolf ? 11.5f : (IsBoss ? 6.8f : (Archetype == EnemyArchetype.Knight ? 7.6f : 9.6f));
            _walkPhase += dt * cycleRate * Mathf.Max(0.25f, _walkBlend);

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

            // Boss 蓄力红圈预警
            float teleU = 0f;
            if (_telegraphing && _telegraphRing != null)
            {
                _telegraphElapsed += dt;
                teleU = Mathf.Clamp01(_telegraphElapsed / _telegraphDur);
                rootX += Mathf.Sin(_telegraphElapsed * 56f) * 0.06f;
                sx *= 1f + teleU * 0.11f;
                sy *= 1f - teleU * 0.07f;
                float pulse = 0.55f + 0.45f * Mathf.Sin(_telegraphElapsed * 24f);
                _telegraphRing.color = new Color(1f, 0.14f, 0.12f, (0.35f + 0.55f * teleU) * pulse);
                _telegraphRing.transform.localScale = new Vector3(Mathf.Lerp(1.6f, 3.2f, teleU), Mathf.Lerp(0.55f, 1.05f, teleU), 1f);
            }

            if (_articulated)
                ApplyArticulatedPose(atkPhase, teleU, ref rootX, ref rootY, ref rootRot);
            else
                ApplyFallbackPose(atkPhase, ref rootX, ref rootY, ref rootRot);

            _rigRoot.localPosition = new Vector3(rootX, rootY, 0f);
            _rigRoot.localScale = new Vector3(sx, sy, 1f);
            _rigRoot.localRotation = Quaternion.Euler(0f, 0f, rootRot);

            // 闪白衰减
            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
                _mat.SetFloat(PropFlashAmount, 0.72f * Mathf.SmoothStep(0f, 1f, _flashTimer / 0.10f));
            }
            else if (_telegraphing)
            {
                // Boss 蓄力期间全身微微泛起炽热赤金光！
                _mat.SetColor(PropFlashColor, new Color(1f, 0.42f, 0.14f, 1f));
                _mat.SetFloat(PropFlashAmount, 0.14f + 0.24f * teleU * (0.6f + 0.4f * Mathf.Sin(_telegraphElapsed * 22f)));
            }
            else
            {
                _mat.SetFloat(PropFlashAmount, 0f);
            }

            if (_hpFill != null)
            {
                float ratio = unit.MaxHp > 0 ? Mathf.Clamp01((float)unit.Hp / unit.MaxHp) : 0f;
                _hpFill.localScale = new Vector3(ratio, 1f, 1f);
            }

            return true;
        }

        void ApplyArticulatedPose(float atkPhase, float teleU, ref float rootX, ref float rootY, ref float rootRot)
        {
            float breath = Mathf.Sin(_idleTime * 3.8f + _animSeed);
            float walkSin = Mathf.Sin(_walkPhase);
            float walkCos = Mathf.Cos(_walkPhase);
            float stepBounce = Mathf.Abs(walkSin); // 每迈出半步一次自然弹跳

            // ---------- 1. 待机呼吸 + 行走步态（按 5 种怪型定制幅度！） ----------
            float legAmp = Archetype switch
            {
                EnemyArchetype.Wolf => 34f,
                EnemyArchetype.Goblin => 29f,
                EnemyArchetype.Archer => 24f,
                EnemyArchetype.Knight => 22f,
                _ => 21f // Boss 炎魔牛王沉稳重踏
            };
            float armWalkAmp = Archetype switch
            {
                EnemyArchetype.Wolf => 26f,
                EnemyArchetype.Goblin => 24f,
                EnemyArchetype.Archer => 10f, // 持弓稳重
                EnemyArchetype.Knight => 12f, // 握长戟微晃
                _ => 22f
            };
            float bobAmp = Archetype == EnemyArchetype.Wolf ? 0.085f : (IsBoss ? 0.075f : 0.065f);

            // 双腿真实迈步旋转 + 迈步抬脚（支撑腿压地，迈步腿抬离草皮！）
            float lfRot = walkSin * legAmp * _walkBlend;
            float lbRot = -walkSin * legAmp * _walkBlend;
            float lfLift = Mathf.Max(0f, walkCos) * 0.095f * _walkBlend;
            float lbLift = Mathf.Max(0f, -walkCos) * 0.095f * _walkBlend;
            float lfShiftX = -walkSin * 0.055f * _walkBlend;
            float lbShiftX = walkSin * 0.055f * _walkBlend;

            // 躯干前倾冲锋 + 步态上下律动 + 呼吸起伏
            float torsoY = breath * 0.022f + stepBounce * bobAmp * _walkBlend;
            float torsoX = 0f;
            float torsoRot = (Archetype == EnemyArchetype.Wolf ? 7f : 4.5f) * _walkBlend + walkCos * 3.2f * _walkBlend + breath * 1.4f;
            float headRot = -torsoRot * 0.45f + Mathf.Sin(_idleTime * 3.8f + _animSeed - 0.6f) * 3.5f;

            float afRot = -walkSin * armWalkAmp * _walkBlend + breath * 3.0f;
            float abRot = walkSin * armWalkAmp * _walkBlend - breath * 2.8f;
            Vector3 afOff = Vector3.zero;
            Vector3 abOff = Vector3.zero;
            float tailRot = Mathf.Sin(_idleTime * 5.2f + _animSeed) * 10f + Mathf.Sin(_walkPhase * 1.1f) * 18f * _walkBlend;

            // ---------- 2. Boss 蓄力预警：深蹲 + 双拳高举震颤！ ----------
            if (IsBoss && teleU > 0f)
            {
                float e = Mathf.SmoothStep(0f, 1f, teleU);
                torsoY -= 0.12f * e;
                torsoRot -= 12f * e;
                headRot += 14f * e;
                afRot = Mathf.Lerp(afRot, -74f, e);
                abRot = Mathf.Lerp(abRot, 72f, e);
                afOff += new Vector3(0.06f * e, 0.14f * e, 0f);
                abOff += new Vector3(-0.06f * e, 0.14f * e, 0f);
                lfRot = Mathf.Lerp(lfRot, 14f, e);
                lbRot = Mathf.Lerp(lbRot, -14f, e);
            }

            // ---------- 3. 四拍攻击动画（前摇蓄力 [0..1] → 极速挥击 [1..1.7] → 回位 [1.7..3]） ----------
            if (atkPhase > 0f)
            {
                float wind = 0f;   // 0..1 蓄力强度
                float strike = 0f; // 0..1 打击前冲强度
                if (atkPhase <= 1f)
                {
                    wind = EaseOutCubic(atkPhase);
                }
                else if (atkPhase <= 1.72f)
                {
                    float u = (atkPhase - 1f) / 0.72f;
                    float swing = EaseOutQuint(u);
                    wind = 1f - swing;
                    strike = swing;
                }
                else
                {
                    float rec = (atkPhase - 1.72f) / 1.28f;
                    strike = 1f - EaseOutCubic(rec);
                }

                if (Archetype == EnemyArchetype.Goblin)
                {
                    // 朽木矿工：高举狼牙棒过顶 → 狠狠砸下 + 前扑 + 左手兽骨反平衡！
                    torsoRot += -14f * wind + 18f * strike;
                    torsoX += 0.08f * wind - 0.16f * strike;
                    torsoY += 0.05f * wind - 0.05f * strike;
                    afRot = -68f * wind + 56f * strike;
                    abRot = 24f * wind - 32f * strike;
                    headRot += -10f * wind + 12f * strike;
                    rootX += 0.07f * wind - 0.28f * strike;
                    lfRot += 16f * strike;
                    lbRot += -18f * strike;
                }
                else if (Archetype == EnemyArchetype.Wolf)
                {
                    // 狂啸影狼：压低身子蓄势龇牙 → 暴起腾跃扑咬 + 利爪撕裂！
                    torsoY += -0.10f * wind + 0.09f * Mathf.Sin(strike * Mathf.PI);
                    torsoRot += -11f * wind + 16f * strike;
                    headRot += -14f * wind + 18f * strike;
                    afRot = -52f * wind + 62f * strike;
                    abRot = 28f * wind - 36f * strike;
                    tailRot += -24f * wind + 32f * strike;
                    rootX += 0.12f * wind - 0.44f * strike;
                    rootY += Mathf.Sin(strike * Mathf.PI) * 0.18f;
                    lfRot += -22f * wind + 32f * strike;
                    lbRot += 18f * wind - 28f * strike;
                }
                else if (Archetype == EnemyArchetype.Archer)
                {
                    // 沼泽骨弓：稳扎马步抬弓瞄准 + 后手大幅向后拉满弓弦 → 放箭瞬间弓臂微震回弹！
                    torsoRot += -9f * wind + 5f * strike;
                    headRot += 6f * wind - 4f * strike;
                    afRot = -18f * wind + 8f * strike;
                    afOff += new Vector3(-0.04f * wind, 0.05f * wind, 0f);
                    abRot = -22f * wind + 18f * strike;
                    abOff += new Vector3(0.14f * wind - 0.03f * strike, 0.04f * wind, 0f);
                    rootX += 0.05f * wind + 0.04f * strike; // 放箭微后坐力
                }
                else if (Archetype == EnemyArchetype.Knight)
                {
                    // 掘墓铁卫：重甲沉身拉戟蓄势 → 踏步重戟猛刺下劈！
                    torsoRot += -14f * wind + 15f * strike;
                    torsoX += 0.10f * wind - 0.18f * strike;
                    afRot = -46f * wind + 36f * strike;
                    afOff += new Vector3(0.14f * wind - 0.24f * strike, 0.10f * wind - 0.04f * strike, 0f);
                    abRot = -28f * wind + 26f * strike;
                    rootX += 0.08f * wind - 0.34f * strike;
                    lfRot += 18f * strike;
                    lbRot += -20f * strike;
                }
                else // BossTreant（炎魔牛王）
                {
                    if (_atkIsBossSlam)
                    {
                        // 炎魔重砸：双拳从天而降暴砸大地 + 躯干猛压！
                        torsoRot += -16f * wind + 22f * strike;
                        torsoY += 0.12f * wind - 0.14f * strike;
                        headRot += 14f * wind - 18f * strike;
                        afRot = -78f * wind + 58f * strike;
                        abRot = 74f * wind - 52f * strike;
                        rootX += -0.45f * strike;
                    }
                    else
                    {
                        // 炎魔普攻：单巨爪高举蓄焰 → 霸道重拳横扫砸击！
                        torsoRot += -15f * wind + 19f * strike;
                        headRot += -10f * wind + 14f * strike;
                        afRot = -70f * wind + 56f * strike;
                        abRot = 28f * wind - 26f * strike;
                        rootX += 0.10f * wind - 0.42f * strike;
                    }
                }
            }

            // ---------- 4. 应用变换到全部解剖骨骼 ----------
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
            if (_legFront != null)
            {
                _legFront.localPosition = _legFrontRest + new Vector3(lfShiftX, lfLift + torsoY * 0.35f, 0f);
                _legFront.localRotation = Quaternion.Euler(0f, 0f, lfRot);
            }
            if (_legBack != null)
            {
                _legBack.localPosition = _legBackRest + new Vector3(lbShiftX, lbLift + torsoY * 0.35f, 0f);
                _legBack.localRotation = Quaternion.Euler(0f, 0f, lbRot);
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
