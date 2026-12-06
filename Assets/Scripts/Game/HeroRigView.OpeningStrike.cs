using UnityEngine;

namespace ShadowForge
{
    public sealed partial class HeroRigView
    {
        BodyPose _strikeEntry;
        Vector2 _strikeFar, _strikeNear;
        bool _keepStance, _farSupports;
        float _strikeContact;
        BodyPose _linkGuard;
        bool _contactClockStartsNextTick;

        static bool IsSwordStrike(HeroAnimState s) =>
            s == HeroAnimState.Attack1 || s == HeroAnimState.Attack2 || s == HeroAnimState.Attack3;

        /// <summary>
        /// 物理落地弓步解算：
        /// 1) 继承当前支撑脚位置 0 滑步；
        /// 2) 出剑前顺势跨出稳固弓步，第三式断岳斩跨距展开至宽弓步，后腿充分蹬直传导腰腿合力！
        /// </summary>
        void ChooseStrikeFooting(HeroAnimState nextState)
        {
            var f = _strikeEntry.FootFarPos;
            var n = _strikeEntry.FootNearPos;
            _farSupports = Mathf.Abs(f.y - n.y) > 0.008f ? f.y < n.y : f.x < n.x;

            if (nextState == HeroAnimState.Attack3)
            {
                if (f.x >= n.x)
                {
                    _farSupports = false;
                    float rearX = Mathf.Clamp(n.x, -0.30f, -0.18f);
                    float frontX = Mathf.Clamp(Mathf.Max(f.x + 0.11f, rearX + 0.58f), 0.25f, 0.36f);
                    _strikeNear = new Vector2(rearX, GroundFootY);
                    _strikeFar = new Vector2(frontX, GroundFootY);
                }
                else
                {
                    _farSupports = true;
                    float rearX = Mathf.Clamp(f.x, -0.30f, -0.18f);
                    float frontX = Mathf.Clamp(Mathf.Max(n.x + 0.11f, rearX + 0.58f), 0.25f, 0.36f);
                    _strikeFar = new Vector2(rearX, GroundFootY);
                    _strikeNear = new Vector2(frontX, GroundFootY);
                }
                return;
            }

            float support = _farSupports ? f.x : n.x;
            float other = _farSupports ? n.x : f.x;
            float minSpan = nextState == HeroAnimState.Idle ? 0.37f : 0.48f;
            float landing = support > 0.04f
                ? Mathf.Min(other, support - minSpan)
                : Mathf.Max(other, support + minSpan);
            landing = Mathf.Clamp(landing, -0.30f, 0.31f);
            _strikeFar = new Vector2(_farSupports ? support : landing, GroundFootY);
            _strikeNear = new Vector2(_farSupports ? landing : support, GroundFootY);
        }

        static BodyPose StrikeKey(float x, float y, float sx, float sy, float chest, float head,
            float hx, float hy, float gx, float gy, float blade)
        {
            var p = BodyPose.IdleDefault;
            p.BodyX = x; p.BodyY += y;
            p.ScaleX = sx; p.ScaleY = sy;
            p.TorsoRot = chest; p.HeadRot = head;
            p.FarHandPos = new Vector2(hx, hy);
            p.NearHandPos = new Vector2(gx, gy);
            p.WpWorldRot = blade;
            return p;
        }

        static float Beat(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        readonly struct Cut
        {
            public readonly BodyPose Load, Lead, Hit, Through, Guard;
            public readonly float Tail, Recover;
            public readonly float PeakSmearY;
            public readonly float SmearRotZ;
            public readonly bool SmearFlipY;
            public readonly float SmearScale;
            public readonly float StepLift;

            public Cut(BodyPose load, BodyPose lead, BodyPose hit, BodyPose through, BodyPose guard,
                float tail, float recover, float peakSmearY, float smearRotZ, bool smearFlipY, float smearScale, float stepLift)
            {
                Load = load; Lead = lead; Hit = hit; Through = through; Guard = guard;
                Tail = tail; Recover = recover;
                PeakSmearY = peakSmearY; SmearRotZ = smearRotZ; SmearFlipY = smearFlipY;
                SmearScale = smearScale; StepLift = stepLift;
            }
        }

        // 严格符合人体手腕生物力学 + 一气呵成无缝衔接的顶级三连重剑式：
        // - 第一式「断风劈」：直接从肩头(+62°)提肘举剑蓄势(+48°) -> 胸腰先扑形成鞭打张力 -> 手臂顺直前劈(-88°) -> 沉实低势收剑(-104°)，直连二式！
        // - 第二式「游龙挑」：承接低势沉膝压剑(-116°) -> 腿腰腾跃逆撩斜上(-38°) -> 手臂外展顺势回肩(+56°)，直连三式且绝不挡脸！
        // - 第三式「断岳重斩」：提腿踏步、重剑横拉背后蓄满劲(+74°) -> 宽弓步猛砸(-90° -> -116°) -> 优雅外甩回肩弧线稳落肩脊(+62°)！
        static readonly Cut Down = new Cut(
            StrikeKey(-0.042f, -0.014f, 0.96f, 1.04f,  10f,  -7f, 0.22f, 0.47f, -0.15f, 0.08f,   48f),
            StrikeKey( 0.045f, -0.036f, 1.02f, 0.98f,  -9f,   7f, 0.31f, 0.44f, -0.18f, 0.09f,   14f),
            StrikeKey( 0.165f, -0.064f, 1.06f, 0.94f, -23f,  16f, 0.46f, 0.21f, -0.24f, 0.06f,  -88f),
            StrikeKey( 0.180f, -0.072f, 1.03f, 0.97f, -25f,  18f, 0.40f, 0.12f, -0.26f, 0.05f, -112f),
            StrikeKey( 0.085f, -0.042f, 1.00f, 1.00f, -15f,  12f, 0.32f, 0.11f, -0.20f, 0.04f, -104f),
            tail: 0.068f, recover: 0.42f, peakSmearY: 1.14f, smearRotZ: 8f, smearFlipY: false, smearScale: 0.94f, stepLift: 0.045f);

        static readonly Cut Rise = new Cut(
            StrikeKey( 0.055f, -0.060f, 1.05f, 0.95f, -18f,  13f, 0.30f, 0.08f, -0.20f, 0.05f, -116f),
            StrikeKey( 0.092f, -0.070f, 1.07f, 0.93f, -20f,  14f, 0.35f, 0.08f, -0.22f, 0.04f, -124f),
            StrikeKey( 0.130f,  0.018f, 0.94f, 1.06f,  -3f,   3f, 0.44f, 0.35f, -0.16f, 0.06f,  -38f),
            StrikeKey( 0.065f,  0.032f, 0.95f, 1.05f,  13f,  -9f, 0.34f, 0.48f, -0.13f, 0.09f,   30f),
            StrikeKey(-0.015f, -0.005f, 1.00f, 1.00f,   4f,  -3f, 0.30f, 0.39f, -0.16f, 0.04f,   56f),
            tail: 0.078f, recover: 0.40f, peakSmearY: 1.14f, smearRotZ: -16f, smearFlipY: true, smearScale: 0.92f, stepLift: 0.040f);

        static readonly Cut Finish = new Cut(
            StrikeKey(-0.075f, -0.034f, 0.94f, 1.06f,  17f, -11f, 0.25f, 0.41f, -0.12f, 0.12f,   74f),
            StrikeKey( 0.048f, -0.054f, 1.00f, 1.00f,  -5f,   5f, 0.33f, 0.46f, -0.16f, 0.10f,   28f),
            StrikeKey( 0.210f, -0.086f, 1.09f, 0.91f, -29f,  20f, 0.47f, 0.18f, -0.26f, 0.05f,  -90f),
            StrikeKey( 0.225f, -0.094f, 1.05f, 0.95f, -31f,  21f, 0.39f, 0.09f, -0.28f, 0.04f, -116f),
            BodyPose.IdleDefault,
            tail: 0.095f, recover: 0.50f, peakSmearY: 1.22f, smearRotZ: 2f, smearFlipY: false, smearScale: 1.14f, stepLift: 0.092f);

        static Cut CutFor(HeroAnimState s) => s == HeroAnimState.Attack1 ? Down :
            s == HeroAnimState.Attack2 ? Rise : Finish;

        static float CuttingArc(float a, float b, float d, float t, float c, float left, float right)
        {
            float v0 = (b - a) / left, v1 = (d - b) / right;
            float v = v0 * v1 > 0f ? Mathf.Sign(v0) * Mathf.Min(Mathf.Abs(v0), Mathf.Abs(v1)) : 0f;
            bool incoming = t < c;
            float u = Mathf.Clamp01(incoming ? 1f + (t - c) / left : (t - c) / right);
            float h = u * u * (3f - 2f * u);
            return incoming ? Mathf.Lerp(a, b, h) + v * left * u * u * (u - 1f)
                            : Mathf.Lerp(b, d, h) + v * right * u * (1f - u) * (1f - u);
        }

        void SampleSwordStrike(float t, out BodyPose pose, out bool inFront, out float smearY,
            out float smearAlpha, out int smearFrame, out bool smearFlipY, out float smearRotZ, out float smearScale)
        {
            float c = _strikeContact;
            Cut cut = CutFor(AnimState);
            float loadEnd = c * 0.45f;
            float leadEnd = c * 0.66f;
            float slashEnd = c + cut.Tail;

            if (t < loadEnd)
            {
                pose = BodyPose.Lerp(_strikeEntry, cut.Load, Beat(t, 0f, loadEnd));
            }
            else if (t < leadEnd)
            {
                pose = BodyPose.Lerp(cut.Load, cut.Lead, Beat(t, loadEnd, leadEnd));
            }
            else if (t < slashEnd)
            {
                if (t < c)
                {
                    float u = EaseOutCubic(Mathf.InverseLerp(leadEnd, c, t));
                    pose = BodyPose.Lerp(cut.Lead, cut.Hit, u);
                }
                else
                {
                    float u = Beat(t, c, slashEnd);
                    pose = BodyPose.Lerp(cut.Hit, cut.Through, u);
                }
                pose.WpWorldRot = CuttingArc(cut.Lead.WpWorldRot, cut.Hit.WpWorldRot, cut.Through.WpWorldRot, t, c, c - leadEnd, cut.Tail);
                pose.FarHandPos.x = CuttingArc(cut.Lead.FarHandPos.x, cut.Hit.FarHandPos.x, cut.Through.FarHandPos.x, t, c, c - leadEnd, cut.Tail);
                pose.FarHandPos.y = CuttingArc(cut.Lead.FarHandPos.y, cut.Hit.FarHandPos.y, cut.Through.FarHandPos.y, t, c, c - leadEnd, cut.Tail);
            }
            else
            {
                float holdEnd = slashEnd + (AnimState == HeroAnimState.Attack3 ? 0.052f : 0.028f);
                float recU = Beat(t, holdEnd, cut.Recover);
                pose = BodyPose.Lerp(cut.Through, cut.Guard, recU);
                // 第三式收剑扛肩时走外展上扬弧线，顺滑甩剑搭肩、绝不直挺挺戳在鼻尖前！
                if (AnimState == HeroAnimState.Attack3 && recU > 0f && recU < 1f)
                {
                    float arc = Mathf.Sin(recU * Mathf.PI);
                    pose.FarHandPos.x += arc * 0.095f;
                    pose.FarHandPos.y += arc * 0.090f;
                }
            }

            // 弓步踏地（落地后 100% 锁地零滑移，后蹬脚在发力斩击瞬间自然踮踵前推，杜绝僵硬平底立正！）
            float land = Beat(t, 0f, c * 0.78f);
            pose.FootFarPos = Vector2.Lerp(_strikeEntry.FootFarPos, _strikeFar, land);
            pose.FootNearPos = Vector2.Lerp(_strikeEntry.FootNearPos, _strikeNear, land);
            float travel = _farSupports ? _strikeNear.x - _strikeEntry.FootNearPos.x : _strikeFar.x - _strikeEntry.FootFarPos.x;
            float lift = Mathf.Max(cut.StepLift * (AnimState == HeroAnimState.Attack3 ? 1f : 0.45f), Mathf.Abs(travel) * 0.30f) * 4f * land * (1f - land);
            if (_farSupports) pose.FootNearPos.y += lift;
            else pose.FootFarPos.y += lift;
            float lungePush = Beat(t, leadEnd, c) * (1f - Beat(t, slashEnd, cut.Recover));
            bool farIsRear = _strikeFar.x < _strikeNear.x;
            float rearTargetRot = -18f * lungePush;
            pose.FootFarRot = Mathf.Lerp(_strikeEntry.FootFarRot, farIsRear ? rearTargetRot : 0f, land);
            pose.FootNearRot = Mathf.Lerp(_strikeEntry.FootNearRot, farIsRear ? 0f : rearTargetRot, land);

            if (t >= leadEnd && t < slashEnd)
            {
                float k = Mathf.Sin(Mathf.InverseLerp(leadEnd, slashEnd, t) * Mathf.PI);
                smearY = Mathf.Lerp(1f, cut.PeakSmearY, k);
            }
            else
            {
                smearY = 1f;
            }

            // 武器与远侧剑臂精准切换前景层：越过头顶前挥时切前景，收剑扛肩时自然退至肩后！
            inFront = t >= leadEnd * 0.92f && t < cut.Recover * (AnimState == HeroAnimState.Attack1 ? 0.98f : 0.76f);

            // 手绘水墨弧形残影（精准卡在剑锋爆发掠过瞬间！）
            float smearStart = leadEnd + (c - leadEnd) * 0.42f;
            float smearEnd = slashEnd + 0.048f;
            smearFlipY = cut.SmearFlipY;
            smearRotZ = cut.SmearRotZ;
            smearScale = cut.SmearScale;
            if (t >= smearStart && t <= smearEnd)
            {
                float su = Mathf.InverseLerp(smearStart, smearEnd, t);
                smearFrame = Mathf.Clamp(Mathf.FloorToInt(su * 4f), 0, 3);
                smearAlpha = su < 0.20f ? Mathf.Lerp(0.35f, 0.94f, su / 0.20f)
                           : su < 0.65f ? 0.94f
                           : Mathf.Lerp(0.94f, 0f, (su - 0.65f) / 0.35f);
            }
            else
            {
                smearAlpha = 0f;
                smearFrame = 0;
            }
        }
    }
}
