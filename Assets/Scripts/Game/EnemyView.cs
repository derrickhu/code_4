using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowForge
{
    /// <summary>
    /// 怪物与关底 Boss 表现组件：
    /// 弹性步态 + 呼吸形变 + 受击纯白爆闪 + 压扁击退 + 头顶精简血条 + Boss 地面红圈蓄力预警。
    /// </summary>
    public sealed class EnemyView : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public bool IsBoss { get; private set; }

        Transform _body;
        SpriteRenderer _sr;
        Material _mat;
        Transform _hpBarRoot;
        Transform _hpFill;
        SpriteRenderer _telegraphRing;

        float _baseScale = 1f;
        float _animSeed;
        float _flashTimer;
        float _squashTimer;
        float _knockUpTimer;
        float _knockUpDur;
        float _knockUpHeight;
        float _attackLungeTimer;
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
            _animSeed = unit.Id * 1.37f;

            var sg = gameObject.AddComponent<SortingGroup>();
            sg.sortingOrder = unit.IsBoss ? 95 : 85 + (unit.Id % 10);

            _baseScale = unit.IsBoss ? 1.52f : (unit.IsElite ? 1.18f : (unit.Type == EnemyArchetype.Wolf ? 0.92f : 0.96f));

            // 脚底阴影
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(transform, false);
            var shSr = sh.AddComponent<SpriteRenderer>();
            shSr.sprite = ArtLib.ShadowOval;
            shSr.sortingOrder = -5;
            sh.transform.localScale = new Vector3(unit.IsBoss ? 2.6f : 1.25f, unit.IsBoss ? 0.95f : 0.55f, 1f);

            // 主体
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;
            _body.localScale = Vector3.one * _baseScale;
            _sr = bodyGo.AddComponent<SpriteRenderer>();
            _sr.sprite = ArtLib.Load(unit.ArtKey);
            _mat = ArtLib.CreateEquipMaterial();
            _sr.sharedMaterial = _mat;
            _sr.sortingOrder = 1;

            // 普通/精英头顶小血条（Boss 用 HUD 顶部 20 管大血条）
            if (!unit.IsBoss)
            {
                BuildMiniHpBar(unit.IsElite ? 2.1f : 1.62f, unit.IsElite ? 1.25f : 0.95f);
            }
            else
            {
                // Boss 地面红圈蓄力预警（铺在主角脚下）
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

        public void TriggerHit(bool isCrit)
        {
            _flashTimer = isCrit ? 0.10f : 0.07f;
            _squashTimer = isCrit ? 0.20f : 0.16f;
            // 对标《无尽宝藏》受击高反差闪白/暴击赤红金闪，让每一刀反馈直击视网膜！
            _mat.SetColor(PropFlashColor, isCrit ? new Color(1f, 0.36f, 0.22f, 1f) : new Color(1f, 0.96f, 0.88f, 1f));
            _mat.SetFloat(PropFlashAmount, isCrit ? 0.70f : 0.50f);
        }

        /// <summary>重击/裂地重斩物理震飞浮空弹跳：让怪物被大地崩裂震离地面再重重摔回，赋予顶级物理打击感！</summary>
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

        public void TriggerAttackLunge() => _attackLungeTimer = 0.22f;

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
        }

        public void TriggerDie()
        {
            if (_dying) return;
            _dying = true;
            _dieTimer = 0f;
            StopTelegraph();
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
            // 复刻《无尽宝藏》割草砍飞爽感：被击杀瞬间斜上方高速旋转弹飞！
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
                _body.Rotate(0f, 0f, -340f * dt);
                float a = Mathf.Clamp01(1f - _dieTimer / 0.42f);
                _sr.color = new Color(1f, 1f, 1f, a);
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

            // 平滑跟随 Sim 位置
            var pos = transform.localPosition;
            float prevX = pos.x;
            pos.x = Mathf.Lerp(pos.x, unit.X, Mathf.Clamp01(dt * 14f));
            pos.y = groundY;
            transform.localPosition = pos;

            bool moving = Mathf.Abs(pos.x - prevX) > 0.004f;
            float t = Time.time * (moving ? 11f : 4.2f) + _animSeed;
            float bob = moving ? Mathf.Abs(Mathf.Sin(t)) * 0.14f : Mathf.Sin(t) * 0.03f;
            float tilt = moving ? Mathf.Sin(t) * 6f : 0f;

            // 攻击前冲
            float lungeX = 0f;
            if (_attackLungeTimer > 0f)
            {
                _attackLungeTimer = Mathf.Max(0f, _attackLungeTimer - dt);
                lungeX = -Mathf.Sin((_attackLungeTimer / 0.22f) * Mathf.PI) * (IsBoss ? 0.55f : 0.35f);
            }

            // 受击压扁弹性
            float sx = _baseScale, sy = _baseScale;
            if (_squashTimer > 0f)
            {
                _squashTimer = Mathf.Max(0f, _squashTimer - dt);
                float s = Mathf.Sin((_squashTimer / 0.16f) * Mathf.PI);
                sx *= (1f + s * 0.24f);
                sy *= (1f - s * 0.20f);
            }

            // 裂地重斩震飞浮空抛物线 + 落地微压扁
            float knockY = 0f;
            if (_knockUpTimer > 0f && _knockUpDur > 0f)
            {
                _knockUpTimer = Mathf.Max(0f, _knockUpTimer - dt);
                float u = 1f - (_knockUpTimer / _knockUpDur);
                knockY = Mathf.Sin(u * Mathf.PI) * _knockUpHeight;
                tilt += (IsBoss ? -7f : -18f) * Mathf.Sin(u * Mathf.PI);
                if (_knockUpTimer <= 0f)
                {
                    _knockUpHeight = 0f;
                    _squashTimer = Mathf.Max(_squashTimer, 0.14f);
                }
            }

            // Boss 蓄力震动与地面红圈扩散
            if (_telegraphing && _telegraphRing != null)
            {
                _telegraphElapsed += dt;
                float u = Mathf.Clamp01(_telegraphElapsed / _telegraphDur);
                lungeX += Mathf.Sin(_telegraphElapsed * 55f) * 0.08f;
                sx *= 1f + u * 0.14f;
                sy *= 1f - u * 0.08f;
                float pulse = 0.55f + 0.45f * Mathf.Sin(_telegraphElapsed * 24f);
                _telegraphRing.color = new Color(1f, 0.14f, 0.12f, (0.35f + 0.55f * u) * pulse);
                _telegraphRing.transform.localScale = new Vector3(Mathf.Lerp(1.6f, 3.2f, u), Mathf.Lerp(0.55f, 1.05f, u), 1f);
            }

            _body.localPosition = new Vector3(lungeX, bob + knockY, 0f);
            _body.localScale = new Vector3(sx, sy, 1f);
            _body.localRotation = Quaternion.Euler(0f, 0f, tilt);

            // 闪白衰减
            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
                _mat.SetFloat(PropFlashAmount, 0.72f*Mathf.SmoothStep(0f,1f,_flashTimer/0.10f));
            }

            // 更新头顶小血条
            if (_hpFill != null)
            {
                float ratio = unit.MaxHp > 0 ? Mathf.Clamp01((float)unit.Hp / unit.MaxHp) : 0f;
                _hpFill.localScale = new Vector3(ratio, 1f, 1f);
            }

            return true;
        }
    }
}
