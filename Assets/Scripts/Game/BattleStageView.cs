using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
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

        BattleSim _sim;
        Camera _cam;
        RectTransform _floatCanvas;
        Vector3 _camBasePos;
        Func<EquipSlot, Vector3> _slotScreenPosProvider;
        Action<EquipSlot> _onSlotVisualEquipped;

        public HeroRigView Hero { get; private set; }
        readonly Dictionary<int, EnemyView> _enemies = new Dictionary<int, EnemyView>();

        // 3 层视差双拼无限循环 + 平滑滚速
        Transform[] _farTiles, _midTiles, _groundTiles;
        float _farW, _midW, _groundW;
        float _smoothScrollSpeed;
        int _lastVisualRevision = -1;

        // 瞬时特效、光柱、飘字、换装飞入流光
        readonly List<TransientFx> _fxList = new List<TransientFx>();
        readonly List<LootBeamFx> _lootBeams = new List<LootBeamFx>();
        readonly List<FloatTextFx> _floatTexts = new List<FloatTextFx>();
        readonly List<EquipFlyOrb> _flyOrbs = new List<EquipFlyOrb>();

        float _hitStopTimer;
        float _shakeTrauma;

        struct TransientFx
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public float Age, Life;
            public Vector3 Vel, StartScale, EndScale;
            public float RotSpeed;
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

        public void Init(BattleSim sim, Camera cam, RectTransform floatLayer)
        {
            _sim = sim;
            _cam = cam;
            _floatCanvas = floatLayer;
            _camBasePos = cam.transform.localPosition;

            BuildParallaxBackground();
            Hero = HeroRigView.Create(transform, new Vector3(BattleSim.HeroX, GroundY, 0f));
            Hero.OnFootstepDust += pos => SpawnDustPuff(pos, 1, 0.55f);
            Hero.SyncAllEquipment(_sim.Equipped, false);
            _lastVisualRevision = _sim.EquipVisualRevision;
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

            _farTiles = BuildLayer(bgRoot, "BgFar", ArtLib.Load("Bg/bg_far"), 5.15f, 1.92f, -60, out _farW, new Color(0.92f, 0.96f, 0.90f, 1f));
            _midTiles = BuildLayer(bgRoot, "BgMid", ArtLib.Load("Bg/bg_mid"), GroundY + 0.15f, 1.12f, -45, out _midW, new Color(0.88f, 0.94f, 0.88f, 1f));
            _groundTiles = BuildLayer(bgRoot, "BgGround", ArtLib.Load("Bg/bg_ground"), GroundY - 0.52f, 1.15f, -25, out _groundW, Color.white);

            var under = new GameObject("UnderFill");
            under.transform.SetParent(bgRoot, false);
            under.transform.localPosition = new Vector3(0f, -4.5f, 0f);
            under.transform.localScale = new Vector3(18f, 9f, 1f);
            var uSr = under.AddComponent<SpriteRenderer>();
            uSr.sprite = ArtLib.WhiteRect;
            uSr.color = ArtLib.Hex("231E1A");
            uSr.sortingOrder = -24;
        }

        Transform[] BuildLayer(Transform parent, string name, Sprite sp, float y, float scale, int order, out float tileWidth, Color tint)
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

        public void Tick(float unscaledDt)
        {
            float battleDt = unscaledDt;
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer = Mathf.Max(0f, _hitStopTimer - unscaledDt);
                battleDt = 0f;
            }

            if (battleDt > 0f)
            {
                _sim.Tick(battleDt);
                ConsumeSimEvents();

                // 双保险换装一致性校对：确保任何途径改过 Equipped 都 100% 同步到主角身上
                if (_lastVisualRevision != _sim.EquipVisualRevision)
                {
                    _lastVisualRevision = _sim.EquipVisualRevision;
                    Hero.SyncAllEquipment(_sim.Equipped, false);
                }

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
                SyncEnemies(battleDt * _sim.SpeedScale);
            }

            TickCameraShake(unscaledDt);
            TickTransientFx(unscaledDt);
            TickLootBeams(unscaledDt);
            TickEquipFlyOrbs(unscaledDt);
            TickFloatTexts(unscaledDt);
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
                                    : HeroAnimState.Attack3);
                        SpawnDustPuff(new Vector3(BattleSim.HeroX - 0.15f, GroundY + 0.02f, 0f), ev.IntParam == 2 ? 3 : 1, 0.7f);
                        ProceduralSfx.I?.Play("slash", ev.IntParam == 2 ? 0.68f : 0.48f);
                        break;

                    case BattleEventType.HeroSkill:
                        var sk = (SkillId)ev.IntParam;
                        if (sk == SkillId.HeavySlash)
                        {
                            Hero.PlayAnim(HeroAnimState.Attack3);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX - 0.15f, GroundY + 0.02f, 0f), 3, 0.9f);
                            ProceduralSfx.I?.Play("slash", 0.72f);
                        }
                        else if (sk == SkillId.Whirlwind)
                        {
                            Hero.PlayAnim(HeroAnimState.Whirlwind);
                            AddShake(0.32f);
                            SpawnFloatingText("旋风斩!", new Vector3(BattleSim.HeroX, GroundY + 2.35f, 0f), ArtLib.Hex("4CE6FF"), 1.35f, true);
                            ProceduralSfx.I?.Play("whirlwind", 0.75f);
                        }
                        else if (sk == SkillId.EarthCleave)
                        {
                            Hero.PlayAnim(HeroAnimState.EarthCleave);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX, GroundY + 0.02f, 0f), 4, 1.0f);
                            SpawnFloatingText("裂地重斩!", new Vector3(BattleSim.HeroX + 0.4f, GroundY + 2.55f, 0f), ArtLib.Hex("FF9828"), 1.45f, true);
                        }
                        break;

                    case BattleEventType.HeroStrikeImpact:
                        // 对标《无尽宝藏》atk_grid：宽厚动漫亮月牙斩 + 交错十字星芒闪光，精准落在刀锋劈下那一毫秒！
                        if (ev.IntParam == 0)
                            SpawnSlashArc(12f, false, 1.85f);
                        else if (ev.IntParam == 1)
                            SpawnSlashArc(-22f, true, 1.85f);
                        else if (ev.IntParam == 2)
                        {
                            SpawnSlashArc(4f, false, 2.28f);
                            AddShake(0.22f);
                        }
                        else if (ev.IntParam == 10) // 狂怒顺劈
                        {
                            SpawnSlashArc(6f, false, 2.55f);
                            AddShake(0.34f);
                            ProceduralSfx.I?.Play("crit", 0.74f);
                        }
                        else if (ev.IntParam == 12) // 裂地重斩落地引爆！
                        {
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 1.45f, GroundY + 0.12f, 0f), Hero.GetSlashColor(), 3.2f);
                            SpawnSlashArc(0f, false, 2.85f);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX + 0.9f, GroundY + 0.05f, 0f), 6, 1.25f);
                            TriggerHitStop(0.055f);
                            AddShake(0.65f);
                            ProceduralSfx.I?.Play("cleave", 0.88f);
                        }
                        break;

                    case BattleEventType.DamageDealt:
                        if (ev.BoolParam2)
                        {
                            Hero.TriggerHitFlash();
                            if (_enemies.TryGetValue(ev.TargetId, out var attacker))
                                attacker.TriggerAttackLunge();
                            SpawnFloatingText($"-{ev.IntParam}", new Vector3(BattleSim.HeroX + UnityEngine.Random.Range(-0.3f, 0.3f), GroundY + 1.85f, 0f), ArtLib.Hex("FF4B55"), ev.BoolParam ? 1.25f : 0.92f, ev.BoolParam);
                            if (ev.BoolParam) AddShake(0.45f);
                        }
                        else
                        {
                            Vector3 hitPos = new Vector3(BattleSim.HeroX + 1.45f, GroundY + 1.15f, 0f);
                            if (_enemies.TryGetValue(ev.TargetId, out var target))
                            {
                                target.TriggerHit(ev.BoolParam);
                                hitPos = target.transform.localPosition + new Vector3(UnityEngine.Random.Range(-0.24f, 0.24f), target.IsBoss ? 2.0f : 1.15f, 0f);
                            }
                            SpawnHitSparks(hitPos, ev.BoolParam ? ArtLib.Hex("FF9E2C") : Hero.GetSlashColor(), ev.BoolParam ? 6 : 3);
                            SpawnFloatingText(
                                ev.BoolParam ? $"{ev.IntParam}!" : ev.IntParam.ToString(),
                                hitPos + Vector3.up * 0.25f,
                                ev.BoolParam ? ArtLib.Hex("FF6B1A") : ArtLib.Hex("FFF4D6"),
                                ev.BoolParam ? 1.38f : 0.96f,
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
                            dead.TriggerDie();
                            if (ev.BoolParam)
                            {
                                TriggerHitStop(0.085f);
                                AddShake(0.75f);
                                SpawnShockwave(dead.transform.localPosition + Vector3.up * 0.4f, ArtLib.Hex("FFD84A"), 3.6f);
                                SpawnFloatingText("BOSS 击破!", dead.transform.localPosition + Vector3.up * 2.4f, ArtLib.Hex("FFD84A"), 1.6f, true);
                                ProceduralSfx.I?.Play("upgrade", 0.85f);
                            }
                        }
                        break;

                    case BattleEventType.BossTelegraph:
                        if (_enemies.TryGetValue(ev.TargetId, out var bossT))
                            bossT.TriggerTelegraph(ev.FloatParam);
                        break;

                    case BattleEventType.BossSlam:
                        if (_enemies.TryGetValue(ev.TargetId, out var bossS))
                            bossS.StopTelegraph();
                        SpawnShockwave(new Vector3(BattleSim.HeroX + 0.3f, GroundY + 0.15f, 0f), ArtLib.Hex("FF3B30"), 3.0f);
                        AddShake(0.68f);
                        ProceduralSfx.I?.Play("boss_slam", 0.88f);
                        break;

                    case BattleEventType.LootDropped:
                        SpawnLootBeam(ev.Item, ev.FloatParam);
                        ProceduralSfx.I?.Play(ev.Item.Rarity >= Rarity.Epic ? "loot_epic" : "loot", 0.75f);
                        break;

                    case BattleEventType.EquipChanged:
                        OnHeroEquipChanged(ev.Item, ev.IntParam);
                        break;

                    case BattleEventType.EquipSalvaged:
                        ProceduralSfx.I?.Play("salvage", 0.45f);
                        break;

                    case BattleEventType.ForgeUpgraded:
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.6f, 0f), ArtLib.Hex("FFBE3B"), 2.4f);
                        SpawnFloatingText($"祝福熔炉 Lv.{ev.IntParam}!", new Vector3(BattleSim.HeroX, GroundY + 2.5f, 0f), ArtLib.Hex("FFD44A"), 1.38f, true);
                        ProceduralSfx.I?.Play("upgrade", 0.85f);
                        break;

                    case BattleEventType.LevelUp:
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.4f, 0f), ArtLib.Hex("6CF5FF"), 2.2f);
                        SpawnFloatingText($"升级 Lv.{ev.IntParam}!", new Vector3(BattleSim.HeroX, GroundY + 2.4f, 0f), ArtLib.Hex("6CF5FF"), 1.32f, true);
                        ProceduralSfx.I?.Play("upgrade", 0.72f);
                        break;

                    case BattleEventType.HeroRevived:
                        Hero.PlayAnim(HeroAnimState.Idle);
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.4f, 0f), ArtLib.Hex("FFD84A"), 2.6f);
                        break;
                }
            }
        }

        /// <summary>业界顶级实时换装完整演出：立刻上身 + 部位星尘爆发 + 底部槽位流光飞入 + 战力飘字 + 底部格同步高亮。</summary>
        void OnHeroEquipChanged(EquipItem item, int powerDelta)
        {
            if (item == null) return;
            _lastVisualRevision = _sim.EquipVisualRevision;
            Hero.ApplySlot(item.Slot, item, true);
            _onSlotVisualEquipped?.Invoke(item.Slot);

            Color rc = ArtLib.Hex(SimBalance.RarityHex[(int)item.Rarity]);
            Vector3 slotWorld = Hero.GetSlotWorldPos(item.Slot);
            SpawnHitSparks(slotWorld, rc, item.Rarity >= Rarity.Epic ? 10 : 6);
            SpawnEquipFlyIn(item.Slot, rc);

            // 穿戴文字反馈：部位名 + 战力提升（位置居中偏右避免贴边）
            if (powerDelta > 0)
            {
                SpawnFloatingText($"穿戴 {item.Name}", new Vector3(BattleSim.HeroX + 0.65f, GroundY + 2.68f, 0f), rc, 0.92f, false);
                SpawnFloatingText($"战力 +{powerDelta} ▲", new Vector3(BattleSim.HeroX + 0.65f, GroundY + 2.18f, 0f), ArtLib.Hex("5EFF8C"), 1.02f, true);
            }
            else if (powerDelta == 0)
            {
                SpawnFloatingText($"穿戴 {item.Name}", new Vector3(BattleSim.HeroX + 0.65f, GroundY + 2.40f, 0f), rc, 0.92f, false);
            }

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

        void SyncEnemies(float dt)
        {
            var simMap = new Dictionary<int, EnemyUnit>(_sim.Enemies.Count);
            for (int i = 0; i < _sim.Enemies.Count; i++)
            {
                var u = _sim.Enemies[i];
                simMap[u.Id] = u;
                if (!u.Dead && !_enemies.ContainsKey(u.Id))
                    _enemies[u.Id] = EnemyView.Create(transform, u, GroundY);
            }

            var toRemove = new List<int>();
            foreach (var kv in _enemies)
            {
                simMap.TryGetValue(kv.Key, out var u);
                if (!kv.Value.TickView(u, dt, GroundY))
                    toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
                _enemies.Remove(toRemove[i]);
        }

        void SpawnSlashArc(float rotZ, bool flipY, float scale)
        {
            var go = new GameObject("SlashArc");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(BattleSim.HeroX + 1.15f, GroundY + 0.88f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.SlashArc;
            sr.sortingOrder = 140;
            Color col = Hero.GetSlashColor();
            sr.color = col;

            float sy = flipY ? -scale : scale;
            _fxList.Add(new TransientFx
            {
                Go = go,
                Sr = sr,
                Age = 0f,
                Life = 0.22f,
                Vel = new Vector3(1.6f, 0f, 0f),
                StartScale = new Vector3(scale * 0.78f, sy * 0.86f, 1f),
                EndScale = new Vector3(scale * 1.32f, sy * 1.18f, 1f),
                RotSpeed = flipY ? 180f : -220f,
                BaseCol = col
            });

            // 叠加交错亮白十字星芒（复刻《无尽宝藏》厚重二次元刀光爆发！）
            for (int i = 0; i < 2; i++)
            {
                var st = new GameObject("SlashStar");
                st.transform.SetParent(transform, false);
                st.transform.localPosition = new Vector3(BattleSim.HeroX + 1.35f + i * 0.45f, GroundY + 0.75f + (i == 0 ? 0.22f : -0.14f), 0f);
                st.transform.localRotation = Quaternion.Euler(0f, 0f, 35f + i * 25f);
                var ssr = st.AddComponent<SpriteRenderer>();
                ssr.sprite = ArtLib.SparkStar;
                ssr.sortingOrder = 144;
                Color sc = Color.Lerp(col, Color.white, 0.55f);
                ssr.color = sc;
                _fxList.Add(new TransientFx
                {
                    Go = st,
                    Sr = ssr,
                    Age = 0f,
                    Life = 0.16f,
                    Vel = new Vector3(0.6f, 0f, 0f),
                    StartScale = Vector3.one * (scale * 0.65f),
                    EndScale = Vector3.one * (scale * 1.10f),
                    RotSpeed = 90f,
                    BaseCol = sc
                });
            }
        }

        void SpawnDustPuff(Vector3 pos, int count, float sizeMult)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Dust");
                go.transform.SetParent(transform, false);
                go.transform.position = pos + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), 0.04f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.CircleSoft;
                sr.sortingOrder = 98;
                Color col = new Color(0.76f, 0.72f, 0.60f, 0.55f);
                sr.color = col;

                float s = UnityEngine.Random.Range(0.22f, 0.36f) * sizeMult;
                _fxList.Add(new TransientFx
                {
                    Go = go,
                    Sr = sr,
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.24f, 0.36f),
                    Vel = new Vector3(UnityEngine.Random.Range(-1.4f, -0.35f), UnityEngine.Random.Range(0.35f, 0.95f), 0f),
                    StartScale = Vector3.one * s,
                    EndScale = Vector3.one * (s * 2.1f),
                    RotSpeed = 0f,
                    BaseCol = col
                });
            }
        }

        void SpawnShockwave(Vector3 pos, Color col, float maxScale)
        {
            var go = new GameObject("ShockWave");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.ShockWave;
            sr.sortingOrder = 135;
            sr.color = col;

            _fxList.Add(new TransientFx
            {
                Go = go,
                Sr = sr,
                Age = 0f,
                Life = 0.34f,
                Vel = Vector3.zero,
                StartScale = new Vector3(0.45f, 0.3f, 1f),
                EndScale = new Vector3(maxScale, maxScale * 0.65f, 1f),
                RotSpeed = 0f,
                BaseCol = col
            });
        }

        void SpawnHitSparks(Vector3 pos, Color col, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Spark");
                go.transform.SetParent(transform, false);
                go.transform.position = pos;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.SparkStar;
                sr.sortingOrder = 145;
                sr.color = col;
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(2.2f, 5.2f);
                _fxList.Add(new TransientFx
                {
                    Go = go,
                    Sr = sr,
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.18f, 0.28f),
                    Vel = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0f),
                    StartScale = Vector3.one * UnityEngine.Random.Range(0.42f, 0.72f),
                    EndScale = Vector3.one * 0.06f,
                    RotSpeed = UnityEngine.Random.Range(-360f, 360f),
                    BaseCol = col
                });
            }
        }

        void SpawnLootBeam(EquipItem item, float dropX)
        {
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
            float beamH = 0.75f + (int)item.Rarity * 0.30f;
            beamGo.transform.localScale = new Vector3(0.55f + (int)item.Rarity * 0.12f, beamH, 1f);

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
                Life = 0.85f,
                BasePos = basePos,
                Col = col
            });
        }

        public void SpawnFloatingText(string text, Vector3 worldPos, Color col, float scale, bool isCrit)
        {
            if (_floatCanvas == null || _cam == null) return;
            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_floatCanvas, sp, null, out Vector2 lp);
            // 防止左侧主角头上较长中文飘字贴边被裁切
            lp.x = Mathf.Clamp(lp.x, -310f, 310f);

            var go = new GameObject("DmgText");
            go.transform.SetParent(_floatCanvas, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = lp;
            rt.sizeDelta = new Vector2(420f, 96f);

            var t = go.AddComponent<Text>();
            t.font = isCrit ? ArtLib.FontHeavy : ArtLib.FontBold;
            t.fontSize = isCrit ? 48 : 34;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            t.text = text;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.96f);
            outline.effectDistance = isCrit ? new Vector2(3.5f, -3.5f) : new Vector2(2.2f, -2.2f);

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

        void TickCameraShake(float dt)
        {
            if (_cam == null) return;
            if (_shakeTrauma > 0.001f)
            {
                float amp = _shakeTrauma * _shakeTrauma * 0.28f;
                _cam.transform.localPosition = _camBasePos + new Vector3(
                    UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-amp, amp), 0f);
                _shakeTrauma = Mathf.Max(0f, _shakeTrauma - dt * 2.8f);
            }
            else
            {
                _cam.transform.localPosition = _camBasePos;
            }
        }

        void TickTransientFx(float dt)
        {
            for (int i = _fxList.Count - 1; i >= 0; i--)
            {
                var fx = _fxList[i];
                fx.Age += dt;
                if (fx.Age >= fx.Life)
                {
                    Destroy(fx.Go);
                    _fxList.RemoveAt(i);
                    continue;
                }
                float u = fx.Age / fx.Life;
                fx.Go.transform.position += fx.Vel * dt;
                fx.Go.transform.localScale = Vector3.Lerp(fx.StartScale, fx.EndScale, 1f - Mathf.Pow(1f - u, 2f));
                if (Mathf.Abs(fx.RotSpeed) > 0.1f)
                    fx.Go.transform.Rotate(0f, 0f, fx.RotSpeed * dt);
                var c = fx.BaseCol;
                c.a = (1f - u) * fx.BaseCol.a;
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
                ft.Rt.anchoredPosition += ft.Vel * dt;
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
        }
    }
}
