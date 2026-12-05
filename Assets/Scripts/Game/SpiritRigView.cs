using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 局内双水墨剑灵悬浮伴飞表现层：
    /// - 最多同时渲染 2 只已上阵剑灵，围绕主角后上方轻盈上下盘旋；
    /// - 每次协同触发（Burst / Heal / Shield）爆发灵光并射出追踪剑气或碧波/金钟环。
    /// </summary>
    public sealed class SpiritRigView : MonoBehaviour
    {
        sealed class SpiritVisual
        {
            public GameObject Root;
            public SpriteRenderer AuraSr;
            public SpriteRenderer BladeSr;
            public SpriteRenderer CoreSr;
            public int SpiritId = -1;
            public float FlashTimer;
        }

        struct SpiritBolt
        {
            public GameObject Go;
            public Vector3 StartPos, EndPos;
            public float Age, Life;
        }

        readonly SpiritVisual[] _slots = new SpiritVisual[2];
        readonly List<SpiritBolt> _bolts = new List<SpiritBolt>();
        readonly int[] _lastIds = { -1, -1 };

        public static SpiritRigView Create(Transform parent)
        {
            var go = new GameObject("SpiritRig");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<SpiritRigView>();
            view.BuildSlots();
            return view;
        }

        void BuildSlots()
        {
            for (int i = 0; i < 2; i++)
            {
                var root = new GameObject($"SpiritSlot_{i}");
                root.transform.SetParent(transform, false);
                root.SetActive(false);

                var auraGo = new GameObject("Aura");
                auraGo.transform.SetParent(root.transform, false);
                auraGo.transform.localScale = Vector3.one * 0.72f;
                var auraSr = auraGo.AddComponent<SpriteRenderer>();
                auraSr.sprite = ArtLib.CircleSoft;
                auraSr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
                auraSr.sortingOrder = 112;

                var bladeGo = new GameObject("Blade");
                bladeGo.transform.SetParent(root.transform, false);
                bladeGo.transform.localScale = new Vector3(0.11f, 0.52f, 1f);
                bladeGo.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
                var bladeSr = bladeGo.AddComponent<SpriteRenderer>();
                bladeSr.sprite = ArtLib.WhiteRect;
                bladeSr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
                bladeSr.sortingOrder = 114;

                var coreGo = new GameObject("Core");
                coreGo.transform.SetParent(root.transform, false);
                coreGo.transform.localScale = Vector3.one * 0.24f;
                var coreSr = coreGo.AddComponent<SpriteRenderer>();
                coreSr.sprite = ArtLib.CircleSoft;
                coreSr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
                coreSr.sortingOrder = 116;

                _slots[i] = new SpiritVisual
                {
                    Root = root,
                    AuraSr = auraSr,
                    BladeSr = bladeSr,
                    CoreSr = coreSr
                };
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
                bool active = id >= 0 && id < SkillAndTalentConfig.Spirits.Length;
                sv.Root.SetActive(active);
                if (!active) continue;

                var def = SkillAndTalentConfig.Spirits[id];
                Color c = ArtLib.Hex(def.ColorHex);
                sv.AuraSr.color = new Color(c.r, c.g, c.b, 0.52f);
                sv.BladeSr.color = Color.Lerp(c, Color.white, 0.35f);
                sv.CoreSr.color = Color.white;
            }
        }

        public void TriggerAssist(int slotIdx, int spiritId, Vector3 targetPos)
        {
            slotIdx = Mathf.Clamp(slotIdx, 0, 1);
            var sv = _slots[slotIdx];
            if (!sv.Root.activeSelf) return;
            sv.FlashTimer = 0.36f;

            if (spiritId < 0 || spiritId >= SkillAndTalentConfig.Spirits.Length) return;
            var def = SkillAndTalentConfig.Spirits[spiritId];
            Color c = ArtLib.Hex(def.ColorHex);

            var boltGo = new GameObject("SpiritBolt");
            boltGo.transform.SetParent(transform, false);
            Vector3 start = sv.Root.transform.localPosition;
            Vector3 dir = targetPos - start;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            boltGo.transform.localPosition = start;
            boltGo.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            boltGo.transform.localScale = new Vector3(0.85f, 0.14f, 1f);

            var sr = boltGo.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.CircleSoft;
            sr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
            sr.color = new Color(c.r, c.g, c.b, 0.96f);
            sr.sortingOrder = 148;

            _bolts.Add(new SpiritBolt
            {
                Go = boltGo,
                StartPos = start,
                EndPos = targetPos,
                Age = 0f,
                Life = 0.22f
            });
        }

        public void TickVisual(float dt, Vector3 heroPos)
        {
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                var sv = _slots[i];
                if (!sv.Root.activeSelf) continue;

                float phase = t * 2.6f + i * 2.4f;
                Vector3 offset = i == 0
                    ? new Vector3(-0.78f + Mathf.Cos(phase * 0.7f) * 0.14f, 1.98f + Mathf.Sin(phase) * 0.16f, 0f)
                    : new Vector3(-1.26f + Mathf.Sin(phase * 0.8f) * 0.14f, 1.38f + Mathf.Cos(phase) * 0.15f, 0f);
                sv.Root.transform.localPosition = heroPos + offset;

                float boost = 1f;
                if (sv.FlashTimer > 0f)
                {
                    sv.FlashTimer = Mathf.Max(0f, sv.FlashTimer - dt);
                    boost = 1f + (sv.FlashTimer / 0.36f) * 0.65f;
                }
                sv.Root.transform.localScale = Vector3.one * boost;
                sv.BladeSr.transform.localRotation = Quaternion.Euler(0f, 0f, -22f + Mathf.Sin(phase * 1.4f) * 14f);
            }

            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                var b = _bolts[i];
                b.Age += dt;
                float u = Mathf.Clamp01(b.Age / b.Life);
                if (b.Go != null)
                {
                    b.Go.transform.localPosition = Vector3.Lerp(b.StartPos, b.EndPos, u);
                    float alpha = 1f - u * u;
                    var sr = b.Go.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        var c = sr.color;
                        c.a = alpha;
                        sr.color = c;
                    }
                }
                if (u >= 1f)
                {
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
