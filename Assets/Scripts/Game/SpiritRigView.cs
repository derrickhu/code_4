using System.Collections.Generic;
using ShadowForge.Sim;
using ShadowForge.UI;
using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 8 大 2.5D 立体雕刻剑灵差异化动画参数表（战场伴飞 SpiritRigView 与剑灵阁舞台 UiSpiritStageAnimator 共享同一动作真源）：
    /// - 全 8 只新 2.5D 剑灵统一英雄 3/4 朝右（FlipFacingRight = false），彻底告别扁平贴纸感；
    /// - 御剑仙灵（青霜/太古）：8 字御剑悬浮、轻灵舒展呼吸、前刺齐射冰刃/飞剑；
    /// - 振翅神禽（青鸾/玄凤）：双翼展收反相缩放 + 同步爬升振翅曲线；
    /// - 灵动兽影（墨影灵狐）：轻盈弹性跃动 + 机敏侧倾突袭；
    /// - 盘旋火龙（赤霄火灵）：S 形游龙波浪盘旋 + 赤焰龙枪突刺；
    /// - 镇岳重甲（玄甲灵龟/镇岳金鳌）：沉稳深呼吸浮沉 + 八卦金钟震荡。
    /// </summary>
    public readonly struct SpiritMotionSpec
    {
        public readonly float BobFreq;
        public readonly float BobAmp;
        public readonly float SwayFreq;
        public readonly float SwayAmp;
        public readonly float TiltDeg;
        public readonly float BreathScaleX;
        public readonly float BreathScaleY;
        public readonly bool WingFlapCouple;
        public readonly bool FlipFacingRight;
        public readonly float OrbitSpeed;
        public readonly int BoltCount;
        public readonly Color SecondaryColor;

        public SpiritMotionSpec(
            float bobFreq, float bobAmp, float swayFreq, float swayAmp, float tiltDeg,
            float breathScaleX, float breathScaleY, bool wingFlapCouple, bool flipFacingRight,
            float orbitSpeed, int boltCount, string secondaryHex)
        {
            BobFreq = bobFreq;
            BobAmp = bobAmp;
            SwayFreq = swayFreq;
            SwayAmp = swayAmp;
            TiltDeg = tiltDeg;
            BreathScaleX = breathScaleX;
            BreathScaleY = breathScaleY;
            WingFlapCouple = wingFlapCouple;
            FlipFacingRight = flipFacingRight;
            OrbitSpeed = orbitSpeed;
            BoltCount = boltCount;
            SecondaryColor = ArtLib.Hex(secondaryHex);
        }

        public static SpiritMotionSpec Get(int spiritId)
        {
            switch (spiritId)
            {
                case 0: // 青霜剑灵：飘逸御剑冰仙，双发冰月剑气
                    return new SpiritMotionSpec(2.65f, 0.14f, 1.32f, 0.11f, 5.8f, 0.026f, 0.036f, false, false, 2.25f, 2, "B8F6FF");
                case 1: // 玄甲灵龟：稳重八卦玄龟，水韵护盾
                    return new SpiritMotionSpec(1.80f, 0.08f, 0.90f, 0.055f, 2.8f, 0.038f, 0.030f, false, false, 1.35f, 1, "B8FFD6");
                case 2: // 墨影灵狐：灵动九尾影狐，三矢幽狐灵弹
                    return new SpiritMotionSpec(3.30f, 0.16f, 1.85f, 0.14f, 7.2f, 0.036f, 0.044f, false, false, 2.75f, 3, "E8B8FF");
                case 3: // 碧玉青鸾：优雅展翅神禽，青莲甘霖治愈
                    return new SpiritMotionSpec(3.55f, 0.18f, 1.45f, 0.10f, 5.2f, 0.056f, 0.052f, true, false, 2.10f, 2, "A8FFE4");
                case 4: // 赤霄火灵：S 形盘旋赤焰游龙，双龙焰火枪
                    return new SpiritMotionSpec(2.45f, 0.15f, 2.00f, 0.16f, 6.8f, 0.042f, 0.046f, false, false, 2.65f, 2, "FFD26A");
                case 5: // 镇岳金鳌：厚重金甲神鳌，不动金钟
                    return new SpiritMotionSpec(1.65f, 0.075f, 0.85f, 0.05f, 2.4f, 0.040f, 0.032f, false, false, 1.25f, 1, "FFF0A0");
                case 6: // 幽冥玄凤：炽烈涅槃神凤，圣焰火羽双效
                    return new SpiritMotionSpec(3.45f, 0.18f, 1.55f, 0.12f, 6.2f, 0.060f, 0.054f, true, false, 2.55f, 3, "FFC05C");
                default: // 7 太古剑魂：凌空御万剑至尊，三剑诛仙
                    return new SpiritMotionSpec(2.20f, 0.13f, 1.12f, 0.095f, 3.8f, 0.025f, 0.038f, false, false, 3.00f, 3, "FFF5B8");
            }
        }
    }

    /// <summary>
    /// 局内 2.5D 剑灵伴飞与护法施法演出层（严格对标《无尽宝藏》《英雄没有闪》商业标杆）：
    /// 1. 主战剑灵（Slot 0）：唯一常驻跟随主角身侧的实体剑灵，采用二阶临界阻尼弹簧平滑伴飞、速度耦合倾角、地面耦合投影与 Spirit25D 边缘光体积材质；
    /// 2. 助战护法（Slot 1）：严禁常驻挂在主战场遮挡主角！后台 100% 生效属性与技能，仅在技能触发瞬间以 0.72s「护法灵印·虚影现世」凌空闪现施法后优雅消散；
    /// 3. 四拍丝滑施法编排（蓄势后撤聚能 → 弧线前扑突刺 → 发射手绘全彩光学元素弹道 → 落点星爆与弹性归位），彻底淘汰廉价拉伸圆点！
    /// </summary>
    public sealed class SpiritRigView : MonoBehaviour
    {
        const float CastDuration = 0.62f;
        const float AssistPhantomDuration = 0.76f;

        sealed class SpiritVisual
        {
            public GameObject Root;
            public Transform BodyHolder;
            public SpriteRenderer GroundShadowSr;
            public SpriteRenderer MandalaSr;
            public SpriteRenderer AuraSr;
            public SpriteRenderer BodySr;
            public Material BodyMat;
            public SpriteRenderer FlashSr;
            public readonly SpriteRenderer[] WispSrs = new SpriteRenderer[3];
            public readonly Transform[] WispTrs = new Transform[3];
            public int SpiritId = -1;
            public float CastTimer;
            public float PhantomTimer;
            public bool HasSpawnedPos;
            public Vector3 SmoothPos;
            public Vector3 SmoothVel;
            public Color MainColor = Color.cyan;
            public Color SubColor = Color.white;
            public SpiritMotionSpec Spec;
        }

        struct SpiritBolt
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Vector3 StartPos, CtrlPos, EndPos;
            public float Age, Life;
            public float BaseScaleX, BaseScaleY;
            public bool IsWave;
            public bool IsBurst;
            public bool SpawnImpactBurstOnEnd;
            public Color Col;
        }

        readonly SpiritVisual[] _slots = new SpiritVisual[2];
        readonly List<SpiritBolt> _bolts = new List<SpiritBolt>(32);
        readonly int[] _lastIds = { -1, -1 };

        /// <summary>主战剑灵（Slot 0）当前是否常驻出战显示。</summary>
        public bool IsMainSlotActive => _slots[0] != null && _slots[0].Root != null && _slots[0].Root.activeSelf;

        /// <summary>助战剑灵（Slot 1）是否遵循业界标杆「不常驻主战场（仅触发护法技时短闪现世）」。</summary>
        public bool IsAssistSlotPermanentlyVisible => false;

        /// <summary>助战护法当前是否正在短暂虚影施法现世。</summary>
        public bool IsAssistPhantomActive => _slots[1] != null && _slots[1].PhantomTimer > 0f && _slots[1].Root != null && _slots[1].Root.activeSelf;

        public static SpiritRigView Create(Transform parent)
        {
            var go = new GameObject("SpiritRig");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<SpiritRigView>();
            view.BuildSlots();
            return view;
        }

        void OnDestroy()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_slots[i]?.BodyMat != null)
                {
                    Destroy(_slots[i].BodyMat);
                    _slots[i].BodyMat = null;
                }
            }
        }

        void BuildSlots()
        {
            var mandalaSpr = UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing;
            var burstSpr = UiTokens.UiSprite("fx_gacha_burst") ?? ArtLib.CircleSoft;

            for (int i = 0; i < 2; i++)
            {
                var root = new GameObject($"SpiritSlot_{i}");
                root.transform.SetParent(transform, false);
                root.SetActive(false);

                // 2.5D 地面投影（仅主战常驻剑灵使用，锚定于草地高度随浮空高度反向缩放，立刻确立 3D 空间悬浮感！）
                SpriteRenderer groundShadowSr = null;
                if (i == 0)
                {
                    var shGo = new GameObject("SpiritGroundShadow");
                    shGo.transform.SetParent(transform, false);
                    groundShadowSr = shGo.AddComponent<SpriteRenderer>();
                    groundShadowSr.sprite = ArtLib.ShadowOval;
                    groundShadowSr.color = new Color(0.04f, 0.06f, 0.10f, 0.36f);
                    groundShadowSr.sortingOrder = 52;
                    shGo.SetActive(false);
                }

                // 背后慢旋八卦剑阵灵环（纯黑底光学提取，全彩加法透光！）
                var mandalaGo = new GameObject("SpiritMandala");
                mandalaGo.transform.SetParent(root.transform, false);
                mandalaGo.transform.localScale = Vector3.one * (i == 0 ? 0.24f : 0.30f);
                var mandalaSr = mandalaGo.AddComponent<SpriteRenderer>();
                mandalaSr.sprite = mandalaSpr;
                mandalaSr.sharedMaterial = ArtLib.OpticalGlowSoftMat;
                mandalaSr.sortingOrder = 107;

                // 柔和元素气晕
                var auraGo = new GameObject("Aura");
                auraGo.transform.SetParent(root.transform, false);
                auraGo.transform.localScale = Vector3.one * 1.12f;
                var auraSr = auraGo.AddComponent<SpriteRenderer>();
                auraSr.sprite = ArtLib.CircleSoft;
                auraSr.sharedMaterial = ArtLib.OpticalGlowSoftMat;
                auraSr.sortingOrder = 110;

                var bodyHolder = new GameObject("BodyHolder").transform;
                bodyHolder.SetParent(root.transform, false);

                var bodyGo = new GameObject("SpiritArt");
                bodyGo.transform.SetParent(bodyHolder, false);
                var bodySr = bodyGo.AddComponent<SpriteRenderer>();
                bodySr.sortingOrder = 115;

                // 施法星芒高光
                var flashGo = new GameObject("CastFlash");
                flashGo.transform.SetParent(bodyHolder, false);
                flashGo.transform.localScale = Vector3.one * 0.28f;
                var flashSr = flashGo.AddComponent<SpriteRenderer>();
                flashSr.sprite = burstSpr;
                flashSr.sharedMaterial = ArtLib.OpticalGlowMat;
                flashSr.sortingOrder = 118;
                flashSr.color = new Color(1f, 1f, 1f, 0f);

                var sv = new SpiritVisual
                {
                    Root = root,
                    BodyHolder = bodyHolder,
                    GroundShadowSr = groundShadowSr,
                    MandalaSr = mandalaSr,
                    AuraSr = auraSr,
                    BodySr = bodySr,
                    FlashSr = flashSr
                };

                for (int w = 0; w < 3; w++)
                {
                    var wGo = new GameObject($"Wisp_{w}");
                    wGo.transform.SetParent(root.transform, false);
                    var wSr = wGo.AddComponent<SpriteRenderer>();
                    wSr.sprite = ArtLib.CircleSoft;
                    wSr.sharedMaterial = ArtLib.OpticalGlowMat;
                    wSr.sortingOrder = 120;
                    sv.WispSrs[w] = wSr;
                    sv.WispTrs[w] = wGo.transform;
                }

                _slots[i] = sv;
            }
        }

        public void SyncEquipped(int[] spiritIds)
        {
            if (spiritIds == null) return;
            for (int i = 0; i < 2; i++)
            {
                int id = i < spiritIds.Length ? spiritIds[i] : -1;
                if (_lastIds[i] == id) continue;
                _lastIds[i] = id;
                var sv = _slots[i];
                sv.SpiritId = id;
                bool valid = id >= 0 && id < SkillAndTalentConfig.Spirits.Length;

                // 核心标杆规则：主战（Slot 0）常驻伴飞；助战（Slot 1）不常驻主界面/战场，仅在触发护法技时短闪现世！
                if (i == 0)
                {
                    sv.Root.SetActive(valid);
                    if (sv.GroundShadowSr != null) sv.GroundShadowSr.gameObject.SetActive(valid);
                    sv.HasSpawnedPos = false;
                }
                else
                {
                    sv.PhantomTimer = 0f;
                    sv.Root.SetActive(false);
                }

                if (!valid) continue;

                var def = SkillAndTalentConfig.Spirits[id];
                var spec = SpiritMotionSpec.Get(id);
                Color c = ArtLib.Hex(def.ColorHex);
                sv.Spec = spec;
                sv.MainColor = c;
                sv.SubColor = spec.SecondaryColor;

                var spr = UiTokens.UiSprite($"spirit_{id}");
                sv.BodySr.sprite = spr;
                sv.BodySr.color = Color.white;
                sv.BodySr.flipX = spec.FlipFacingRight;

                if (sv.BodyMat != null) Destroy(sv.BodyMat);
                sv.BodyMat = ArtLib.CreateSpirit25DMaterial(
                    Color.Lerp(c, spec.SecondaryColor, 0.35f),
                    spec.SecondaryColor,
                    rimStrength: i == 0 ? 0.44f : 0.65f,
                    sheenIntensity: i == 0 ? 0.24f : 0.38f,
                    breathAmp: 0.0042f);
                sv.BodySr.sharedMaterial = sv.BodyMat;

                // 按 512px 贴图 PPU 自适应缩放到匀称醒目的 1.24 世界单位（清晰展现 2.5D 雕刻层次，又不遮挡主角动作！）
                float worldSize = i == 0 ? 1.24f : 1.08f;
                float nativeH = (spr != null && spr.bounds.size.y > 0.01f) ? spr.bounds.size.y : 5.12f;
                float s = worldSize / nativeH;
                sv.BodySr.transform.localScale = new Vector3(s, s, 1f);

                // 自适应八卦法阵缩放（512px/100ppu = 5.12u -> 缩放到 1.25u）
                if (sv.MandalaSr.sprite != null && sv.MandalaSr.sprite.bounds.size.y > 0.01f)
                {
                    float ms = (i == 0 ? 1.22f : 1.48f) / sv.MandalaSr.sprite.bounds.size.y;
                    sv.MandalaSr.transform.localScale = Vector3.one * ms;
                }
                if (sv.FlashSr.sprite != null && sv.FlashSr.sprite.bounds.size.y > 0.01f)
                {
                    float fs = 1.55f / sv.FlashSr.sprite.bounds.size.y;
                    sv.FlashSr.transform.localScale = Vector3.one * fs;
                }

                sv.MandalaSr.color = new Color(c.r, c.g, c.b, i == 0 ? 0.42f : 0.72f);
                sv.AuraSr.color = new Color(c.r, c.g, c.b, 0.26f);
                sv.FlashSr.color = new Color(spec.SecondaryColor.r, spec.SecondaryColor.g, spec.SecondaryColor.b, 0f);
                for (int w = 0; w < 3; w++)
                    sv.WispSrs[w].color = Color.Lerp(c, spec.SecondaryColor, w * 0.35f);
            }
        }

        public void TriggerAssist(int slotIdx, int spiritId, Vector3 targetPos)
        {
            slotIdx = Mathf.Clamp(slotIdx, 0, 1);
            var sv = _slots[slotIdx];
            if (spiritId < 0 || spiritId >= SkillAndTalentConfig.Spirits.Length) return;

            // 助战护法（Slot 1）：触发瞬间在主角上方闪现虚影护法灵印，施法完毕自动消散！
            if (slotIdx == 1)
            {
                if (sv.SpiritId != spiritId)
                {
                    var tmp = new[] { _lastIds[0], spiritId };
                    SyncEquipped(tmp);
                }
                sv.PhantomTimer = AssistPhantomDuration;
                sv.CastTimer = CastDuration;
                sv.Root.SetActive(true);
                // 若主战位置已知则锚定于主角头顶斜后方，否则落在目标左侧高空
                Vector3 anchor = _slots[0].HasSpawnedPos
                    ? _slots[0].SmoothPos + new Vector3(0.45f, 0.78f, 0f)
                    : new Vector3(BattleSim.HeroX - 0.35f, targetPos.y + 1.45f, 0f);
                sv.SmoothPos = anchor;
                sv.Root.transform.localPosition = anchor;
            }
            else
            {
                if (!sv.Root.activeSelf) return;
                sv.CastTimer = CastDuration;
            }

            var def = SkillAndTalentConfig.Spirits[spiritId];
            var spec = SpiritMotionSpec.Get(spiritId);
            Color c = ArtLib.Hex(def.ColorHex);
            Vector3 start = sv.Root.transform.localPosition + new Vector3(0.32f, 0.06f, 0f);

            // 轻灵剑灵出招玉音（低频节流，不吵杂）
            ProceduralSfx.I?.Play("spirit_cast", slotIdx == 0 ? 0.36f : 0.42f, 0.09f, 0.35f);

            // 发射端星芒 + 聚灵环
            SpawnImpactBurst(start, spec.SecondaryColor, 0.55f, 1.35f, 0.24f);
            SpawnWaveRing(start, c, 0.40f, 1.50f, 0.26f);

            if (def.Role == SpiritRole.Burst)
            {
                var projSpr = ArtLib.SpiritProjectileSprite(spiritId);
                int count = Mathf.Clamp(spec.BoltCount, 1, 3);
                for (int b = 0; b < count; b++)
                {
                    float spread = (b - (count - 1) * 0.5f) * 0.58f;
                    Vector3 ctrl = (start + targetPos) * 0.5f + new Vector3(0.15f, 0.56f + spread, 0f);
                    Vector3 end = targetPos + new Vector3(0f, spread * 0.22f, 0f);
                    // 保留手绘光学原色为主、叠加轻柔副色高亮
                    Color bCol = b == 1 ? Color.Lerp(Color.white, spec.SecondaryColor, 0.45f) : Color.white;
                    SpawnElementalProjectile(projSpr, start, ctrl, end, bCol, 0.62f, 0.20f + b * 0.05f, b == 0, spec.SecondaryColor);
                }
            }
            else if (def.Role == SpiritRole.Heal)
            {
                var projSpr = ArtLib.SpiritProjectileSprite(spiritId);
                Vector3 ctrlA = (start + targetPos) * 0.5f + new Vector3(0f, 0.72f, 0f);
                Vector3 ctrlB = (start + targetPos) * 0.5f + new Vector3(0f, -0.20f, 0f);
                SpawnElementalProjectile(projSpr, start, ctrlA, targetPos, c, 0.46f, 0.26f, true, c);
                SpawnElementalProjectile(projSpr, start, ctrlB, targetPos, spec.SecondaryColor, 0.40f, 0.30f, false, spec.SecondaryColor);
                SpawnWaveRing(targetPos, c, 0.48f, 2.05f, 0.38f);
            }
            else
            {
                // 护盾系：金钟/玄水八卦流光结界波纹投射至主角
                var projSpr = ArtLib.SpiritProjectileSprite(spiritId);
                Vector3 ctrl = (start + targetPos) * 0.5f + new Vector3(0f, 0.46f, 0f);
                SpawnElementalProjectile(projSpr, start, ctrl, targetPos, spec.SecondaryColor, 0.52f, 0.22f, true, c);
                SpawnWaveRing(targetPos, c, 0.52f, 2.30f, 0.38f);
            }
        }

        void SpawnElementalProjectile(Sprite spr, Vector3 start, Vector3 ctrl, Vector3 end, Color col, float worldWidth, float life, bool burstOnEnd, Color impactCol)
        {
            var go = new GameObject("SpiritProj");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = start;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr ?? ArtLib.CircleSoft;
            sr.sharedMaterial = ArtLib.OpticalGlowMat;
            sr.color = new Color(col.r, col.g, col.b, 0.98f);
            sr.sortingOrder = 149;

            float nativeW = (sr.sprite != null && sr.sprite.bounds.size.x > 0.01f) ? sr.sprite.bounds.size.x : 2f;
            float sc = worldWidth / nativeW;
            go.transform.localScale = new Vector3(sc, sc, 1f);

            Vector3 initDir = (ctrl - start);
            if (initDir.sqrMagnitude > 0.0001f)
                go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(initDir.y, initDir.x) * Mathf.Rad2Deg);

            _bolts.Add(new SpiritBolt
            {
                Go = go,
                Sr = sr,
                StartPos = start,
                CtrlPos = ctrl,
                EndPos = end,
                Age = 0f,
                Life = life,
                BaseScaleX = sc,
                BaseScaleY = sc,
                IsWave = false,
                IsBurst = false,
                SpawnImpactBurstOnEnd = burstOnEnd,
                Col = impactCol
            });
        }

        void SpawnImpactBurst(Vector3 pos, Color col, float startWorld, float endWorld, float life)
        {
            var go = new GameObject("SpiritImpactBurst");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UiTokens.UiSprite("fx_gacha_burst") ?? ArtLib.CircleSoft;
            sr.sharedMaterial = ArtLib.OpticalGlowMat;
            sr.color = new Color(col.r, col.g, col.b, 0.95f);
            sr.sortingOrder = 152;
            float nativeH = (sr.sprite != null && sr.sprite.bounds.size.y > 0.01f) ? sr.sprite.bounds.size.y : 5.12f;
            float s0 = startWorld / nativeH;
            float s1 = endWorld / nativeH;
            go.transform.localScale = Vector3.one * s0;

            _bolts.Add(new SpiritBolt
            {
                Go = go,
                Sr = sr,
                StartPos = pos,
                CtrlPos = pos,
                EndPos = pos,
                Age = 0f,
                Life = life,
                BaseScaleX = s0,
                BaseScaleY = s1,
                IsWave = true,
                IsBurst = true,
                Col = col
            });
        }

        void SpawnWaveRing(Vector3 pos, Color col, float startScale, float endScale, float life)
        {
            var go = new GameObject("SpiritWave");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * startScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.CircleRing;
            sr.sharedMaterial = ArtLib.OpticalGlowSoftMat;
            sr.color = new Color(col.r, col.g, col.b, 0.88f);
            sr.sortingOrder = 146;

            _bolts.Add(new SpiritBolt
            {
                Go = go,
                Sr = sr,
                StartPos = pos,
                CtrlPos = pos,
                EndPos = pos,
                Age = 0f,
                Life = life,
                BaseScaleX = startScale,
                BaseScaleY = endScale,
                IsWave = true,
                IsBurst = false,
                Col = col
            });
        }

        public void TickVisual(float dt, Vector3 heroPos)
        {
            float safeDt = Mathf.Clamp(dt, 0.0001f, 0.05f);
            float t = Time.time;

            // 1. 主战剑灵（Slot 0）：二阶弹簧阻尼丝滑伴飞 + 四拍平滑攻防动画 + 地面投影耦合
            TickMainSpirit(safeDt, t, heroPos);

            // 2. 助战护法（Slot 1）：仅在护法技触发后短暂虚影现世，平时 100% 隐藏不挡画面
            TickAssistPhantom(safeDt, t, heroPos);

            // 3. 更新手绘光学元素弹道、命中星爆与波动环
            TickProjectiles(safeDt);
        }

        void TickMainSpirit(float dt, float t, Vector3 heroPos)
        {
            var sv = _slots[0];
            if (sv == null || !sv.Root.activeSelf) return;

            var sp = sv.Spec;
            float phase = t * sp.BobFreq;
            float swayPhase = t * sp.SwayFreq;

            // 8 字丝滑悬停轨（Lissajous 柔顺轨迹）
            float baseX = -0.88f;
            float baseY = 2.18f;
            float bobY = Mathf.Sin(phase) * sp.BobAmp + Mathf.Sin(phase * 2f) * (sp.BobAmp * 0.16f);
            float swayX = Mathf.Sin(swayPhase) * sp.SwayAmp;

            float bWave = Mathf.Sin(phase);
            float sx = 1f + (sp.WingFlapCouple ? -bWave * sp.BreathScaleX : bWave * sp.BreathScaleX);
            float sy = 1f + bWave * sp.BreathScaleY;
            float tilt = Mathf.Sin(swayPhase) * sp.TiltDeg;

            // 四拍平滑施法编排（蓄势后撤 0~0.24 → 弧线前扑释放 0.24~0.56 → 弹性余韵回位 0.56~1.0）
            float lungeX = 0f, lungeY = 0f, flashA = 0f;
            if (sv.CastTimer > 0f)
            {
                sv.CastTimer = Mathf.Max(0f, sv.CastTimer - dt);
                float p = 1f - (sv.CastTimer / CastDuration);
                if (p < 0.24f)
                {
                    float u = p / 0.24f;
                    float ease = Mathf.Sin(u * Mathf.PI * 0.5f);
                    lungeX = -0.30f * ease;
                    lungeY = 0.16f * ease;
                    sx *= 1f - 0.08f * ease;
                    sy *= 1f + 0.11f * ease;
                    tilt += 9.5f * ease;
                    flashA = ease * 0.58f;
                }
                else if (p < 0.56f)
                {
                    float u = (p - 0.24f) / 0.32f;
                    float punch = Mathf.Sin(u * Mathf.PI);
                    lungeX = Mathf.Lerp(-0.30f, 0.68f, punch);
                    lungeY = sp.WingFlapCouple ? (0.34f * punch) : (0.14f * punch);
                    sx *= 1f + 0.16f * punch;
                    sy *= 1f + 0.12f * punch;
                    tilt -= 13.5f * punch;
                    flashA = (1f - u) * 0.82f;
                }
                else
                {
                    float u = (p - 0.56f) / 0.44f;
                    float settle = (1f - u) * Mathf.Sin(u * Mathf.PI * 1.25f);
                    lungeX = 0.18f * (1f - u) * (1f - u);
                    sx *= 1f - 0.04f * settle;
                    sy *= 1f + 0.04f * settle;
                }
            }

            Vector3 desired = heroPos + new Vector3(baseX + swayX + lungeX, baseY + bobY + lungeY, 0f);
            if (!sv.HasSpawnedPos)
            {
                sv.SmoothPos = desired;
                sv.SmoothVel = Vector3.zero;
                sv.HasSpawnedPos = true;
            }
            else
            {
                // 临界阻尼弹簧随动：起步、冲刺、急停丝般顺滑无硬跳！
                const float stiffness = 34f;
                const float damping = 10.6f;
                Vector3 acc = (desired - sv.SmoothPos) * stiffness - sv.SmoothVel * damping;
                sv.SmoothVel += acc * dt;
                sv.SmoothPos += sv.SmoothVel * dt;
            }

            // 速度耦合银行倾角（水平加速时微微前倾/后仰）
            float velTilt = Mathf.Clamp(-sv.SmoothVel.x * 3.4f, -11f, 11f);
            sv.Root.transform.localPosition = sv.SmoothPos;
            sv.BodyHolder.localScale = new Vector3(sx, sy, 1f);
            sv.BodyHolder.localRotation = Quaternion.Euler(0f, 0f, tilt + velTilt);

            if (sv.BodyMat != null && sv.BodyMat.HasProperty("_FlashAmount"))
                sv.BodyMat.SetFloat("_FlashAmount", flashA * 0.45f);

            // 2.5D 地面投影反向耦合浮空高度
            if (sv.GroundShadowSr != null)
            {
                float height = Mathf.Max(0.4f, sv.SmoothPos.y - heroPos.y);
                float hNorm = Mathf.Clamp01((height - 1.5f) / 1.4f);
                sv.GroundShadowSr.transform.localPosition = new Vector3(sv.SmoothPos.x, heroPos.y + 0.08f, 0f);
                float shW = Mathf.Lerp(1.05f, 0.68f, hNorm);
                sv.GroundShadowSr.transform.localScale = new Vector3(shW, shW * 0.72f, 1f);
                var sc = sv.GroundShadowSr.color;
                sc.a = Mathf.Lerp(0.38f, 0.18f, hNorm);
                sv.GroundShadowSr.color = sc;
            }

            // 背后慢旋八卦阵 + 呼吸光晕 + 施法星芒
            sv.MandalaSr.transform.Rotate(0f, 0f, 28f * dt);
            float mPulse = 1f + 0.06f * Mathf.Sin(phase * 1.15f) + flashA * 0.25f;
            if (sv.MandalaSr.sprite != null && sv.MandalaSr.sprite.bounds.size.y > 0.01f)
            {
                float baseMs = 1.22f / sv.MandalaSr.sprite.bounds.size.y;
                sv.MandalaSr.transform.localScale = Vector3.one * (baseMs * mPulse);
            }
            sv.AuraSr.transform.localScale = Vector3.one * (1.06f + 0.10f * Mathf.Sin(phase) + flashA * 0.38f);
            var fc = sv.SubColor;
            fc.a = flashA;
            sv.FlashSr.color = fc;
            sv.FlashSr.transform.Rotate(0f, 0f, -95f * dt);

            // 3 颗真 3D 椭圆绕体灵火（前后深度切层）
            for (int w = 0; w < 3; w++)
            {
                float ang = t * sp.OrbitSpeed + w * 2.0944f;
                float ox = Mathf.Cos(ang) * 0.62f;
                float oy = Mathf.Sin(ang) * 0.24f + Mathf.Cos(ang * 2f) * 0.05f;
                float depth = Mathf.Sin(ang);
                sv.WispTrs[w].localPosition = new Vector3(ox, oy, 0f);
                float wScale = Mathf.Lerp(0.18f, 0.095f, (depth + 1f) * 0.5f) * (1f + flashA * 0.45f);
                sv.WispTrs[w].localScale = Vector3.one * wScale;
                sv.WispSrs[w].sortingOrder = depth < 0f ? 121 : 109;
            }
        }

        void TickAssistPhantom(float dt, float t, Vector3 heroPos)
        {
            var sv = _slots[1];
            if (sv == null || !sv.Root.activeSelf) return;

            sv.PhantomTimer -= dt;
            if (sv.PhantomTimer <= 0f)
            {
                sv.PhantomTimer = 0f;
                sv.Root.SetActive(false);
                return;
            }

            float p = 1f - (sv.PhantomTimer / AssistPhantomDuration);
            // 0~0.20 灵印展开现世 → 0.20~0.72 凌空施法稳态 → 0.72~1.0 化光消散
            float alpha = p < 0.20f ? (p / 0.20f) : (p > 0.72f ? (1f - (p - 0.72f) / 0.28f) : 1f);
            float pop = p < 0.22f ? Mathf.Lerp(0.62f, 1.06f, Mathf.Sin((p / 0.22f) * Mathf.PI * 0.5f)) : Mathf.Lerp(1.06f, 0.96f, (p - 0.22f) / 0.78f);
            float rise = Mathf.Sin(p * Mathf.PI) * 0.22f;
            float lunge = p >= 0.22f && p <= 0.58f ? Mathf.Sin(((p - 0.22f) / 0.36f) * Mathf.PI) * 0.34f : 0f;

            sv.Root.transform.localPosition = heroPos + new Vector3(-0.35f + lunge, 2.88f + rise, 0f);
            sv.BodyHolder.localScale = Vector3.one * pop;
            sv.BodyHolder.localRotation = Quaternion.Euler(0f, 0f, -lunge * 22f);

            var bc = Color.Lerp(Color.white, sv.SubColor, 0.22f);
            bc.a = alpha * 0.92f;
            sv.BodySr.color = bc;
            sv.MandalaSr.transform.Rotate(0f, 0f, -110f * dt);
            var mc = sv.MainColor;
            mc.a = alpha * 0.78f;
            sv.MandalaSr.color = mc;
            var ac = sv.MainColor;
            ac.a = alpha * 0.38f;
            sv.AuraSr.color = ac;
            var fc = sv.SubColor;
            fc.a = p < 0.45f ? alpha * 0.75f : 0f;
            sv.FlashSr.color = fc;
            sv.FlashSr.transform.Rotate(0f, 0f, 140f * dt);

            for (int w = 0; w < 3; w++)
            {
                float ang = t * 3.8f + w * 2.0944f;
                sv.WispTrs[w].localPosition = new Vector3(Mathf.Cos(ang) * 0.58f, Mathf.Sin(ang) * 0.22f, 0f);
                sv.WispTrs[w].localScale = Vector3.one * (0.14f * alpha);
                var wc = sv.WispSrs[w].color;
                wc.a = alpha * 0.85f;
                sv.WispSrs[w].color = wc;
            }
        }

        void TickProjectiles(float dt)
        {
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                var b = _bolts[i];
                b.Age += dt;
                float u = Mathf.Clamp01(b.Age / Mathf.Max(0.01f, b.Life));
                if (b.Go != null)
                {
                    if (b.IsWave)
                    {
                        float ease = 1f - (1f - u) * (1f - u);
                        float sc = Mathf.Lerp(b.BaseScaleX, b.BaseScaleY, ease);
                        b.Go.transform.localScale = Vector3.one * sc;
                        if (b.IsBurst) b.Go.transform.Rotate(0f, 0f, 160f * dt);
                        if (b.Sr != null)
                        {
                            var c = b.Col;
                            c.a = (1f - u) * 0.90f;
                            b.Sr.color = c;
                        }
                    }
                    else
                    {
                        // Ease-in-out 加速感，令剑气飞剑出手极脆、命中极爽！
                        float eu = u * u * (2.4f - 1.4f * u);
                        float inv = 1f - eu;
                        Vector3 prevPos = b.Go.transform.localPosition;
                        Vector3 pos = inv * inv * b.StartPos + 2f * inv * eu * b.CtrlPos + eu * eu * b.EndPos;
                        b.Go.transform.localPosition = pos;
                        Vector3 vel = pos - prevPos;
                        if (vel.sqrMagnitude > 0.000001f)
                            b.Go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg);
                        float stretch = 1f + 0.22f * Mathf.Sin(u * Mathf.PI);
                        b.Go.transform.localScale = new Vector3(b.BaseScaleX * stretch, b.BaseScaleY * (1f - 0.08f * (stretch - 1f)), 1f);
                        float fade = u < 0.82f ? 1f : (1f - (u - 0.82f) / 0.18f);
                        if (b.Sr != null)
                        {
                            var c = b.Sr.color;
                            c.a = fade * 0.98f;
                            b.Sr.color = c;
                        }
                    }
                }
                if (u >= 1f)
                {
                    if (b.SpawnImpactBurstOnEnd)
                    {
                        SpawnImpactBurst(b.EndPos, b.Col, 0.35f, 1.55f, 0.24f);
                        SpawnWaveRing(b.EndPos, b.Col, 0.32f, 1.45f, 0.22f);
                    }
                    if (b.Go != null) Destroy(b.Go);
                    _bolts.RemoveAt(i);
                }
                else
                {
                    _bolts[i] = b;
                }
            }
        }
    }
}
