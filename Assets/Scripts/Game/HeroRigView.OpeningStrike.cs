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

        void ChooseStrikeFooting()
        {
            // 继承接敌当帧的支撑脚。若双脚都着地，以靠后的脚承重。
            var f = _strikeEntry.FootFarPos;
            var n = _strikeEntry.FootNearPos;
            _farSupports = Mathf.Abs(f.y - n.y) > 0.008f ? f.y < n.y : f.x < n.x;
            float support = _farSupports ? f.x : n.x;
            float other = _farSupports ? n.x : f.x;
            // 支撑脚若已经在身前，摆动脚在身后刹住，不跨过支撑腿。
            float landing = support > 0.04f ? Mathf.Min(other, support - 0.22f)
                                               : Mathf.Max(other, support + 0.26f);
            landing = Mathf.Clamp(landing, -0.29f, 0.29f);
            _strikeFar = new Vector2(_farSupports ? support : landing, GroundFootY);
            _strikeNear = new Vector2(_farSupports ? landing : support, GroundFootY);
        }

        // 每行是一张关键姿势：骨盆位移、胸廓/头部角度、持剑手、护身手、剑角。
        // 骨骼和装备共用同一采样结果，接触和余势不受外层指数滤波拖延。
        static BodyPose StrikeKey(float x, float y, float chest, float head,
            float hx, float hy, float gx, float gy, float blade)
        {
            var p = BodyPose.IdleDefault;
            p.BodyX = x; p.BodyY += y;
            p.TorsoRot = chest; p.HeadRot = head;
            p.FarHandPos = new Vector2(hx, hy);
            p.NearHandPos = new Vector2(gx, gy);
            p.WpWorldRot = blade;
            return p;
        }

        static readonly BodyPose Coil = StrikeKey(-0.034f,-0.030f, 11,-7, 0.14f,0.49f, -0.03f,0.23f, 40);
        static readonly BodyPose Drive = StrikeKey(0.025f,-0.038f,-6,5, 0.25f,0.46f, -0.09f,0.21f, 18);
        static readonly BodyPose Contact = StrikeKey(0.10f,-0.052f,-21,14, 0.45f,0.24f, -0.25f,0.12f,-83);
        static readonly BodyPose Follow = StrikeKey(0.12f,-0.060f,-24,16, 0.40f,0.13f, -0.28f,0.10f,-110);
        static readonly BodyPose Gather = StrikeKey(0.045f,-0.025f,-14,11, 0.28f,0.13f, -0.16f,0.15f,-79);

        static float Beat(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a,b,t));

        // 每招用相同的采样器；低位收剑留给上挑，高位收剑留给下劈。
        readonly struct Cut
        {
            public readonly BodyPose Load, Lead, Hit, Through, Guard;
            public readonly float Tail, Recover;
            public Cut(BodyPose load, BodyPose lead, BodyPose hit, BodyPose through, BodyPose guard,
                float tail, float recover)
            {
                Load=load; Lead=lead; Hit=hit; Through=through; Guard=guard; Tail=tail; Recover=recover;
            }
        }

        static readonly Cut Down = new Cut(Coil,Drive,Contact,Follow,Gather,0.055f,0.34f);
        static readonly Cut Rise = new Cut(
            StrikeKey(0.026f,-0.047f,-16,10, 0.26f,0.09f,-0.12f,0.19f,-110),
            StrikeKey(0.058f,-0.055f,-18,12, 0.31f,0.09f,-0.18f,0.17f,-126),
            StrikeKey(0.084f,-0.017f,-6,5, 0.43f,0.32f,-0.22f,0.12f,-47),
            StrikeKey(0.061f,0.009f,9,-7, 0.28f,0.53f,-0.18f,0.11f,27),
            StrikeKey(-0.025f,-0.011f,5,-4, 0.15f,0.49f,-0.04f,0.21f,33),0.073f,0.33f);
        static readonly Cut Finish = new Cut(
            StrikeKey(-0.061f,-0.051f,18,-11, 0.09f,0.53f,0.01f,0.25f,58),
            StrikeKey(0.020f,-0.058f,3,-2, 0.19f,0.53f,-0.06f,0.23f,45),
            StrikeKey(0.145f,-0.077f,-25,17, 0.45f,0.21f,-0.26f,0.12f,-88),
            StrikeKey(0.152f,-0.086f,-28,18, 0.37f,0.09f,-0.28f,0.10f,-119),
            BodyPose.IdleDefault,0.082f,0.46f);

        static Cut CutFor(HeroAnimState s) => s == HeroAnimState.Attack1 ? Down :
            s == HeroAnimState.Attack2 ? Rise : Finish;

        // 两段 Hermite 曲线共用触敌点切线：命中时仍有角速度，越过目标后才减速。
        static float CuttingArc(float a,float b,float d,float t,float c,float left,float right)
        {
            float v0=(b-a)/left, v1=(d-b)/right;
            float v=v0*v1>0f ? Mathf.Sign(v0)*Mathf.Min(Mathf.Abs(v0),Mathf.Abs(v1)) : 0f;
            bool incoming=t<c;
            float u=Mathf.Clamp01(incoming ? 1f+(t-c)/left : (t-c)/right);
            float h=u*u*(3f-2f*u);
            return incoming ? Mathf.Lerp(a,b,h)+v*left*u*u*(u-1f)
                            : Mathf.Lerp(b,d,h)+v*right*u*(1f-u)*(1f-u);
        }

        void SampleSwordStrike(float t, out BodyPose pose, out bool trail, out bool inFront)
        {
            float c = _strikeContact;
            Cut cut=CutFor(AnimState);
            if (t<c*0.42f) pose=BodyPose.Lerp(_strikeEntry,cut.Load,Beat(t,0,c*0.42f));
            else if (t<c*0.60f) pose=BodyPose.Lerp(cut.Load,cut.Lead,Beat(t,c*0.42f,c*0.60f));
            else if (t<c+cut.Tail)
            {
                pose=t<c ? BodyPose.Lerp(cut.Lead,cut.Hit,Beat(t,c*0.60f,c))
                         : BodyPose.Lerp(cut.Hit,cut.Through,Beat(t,c,c+cut.Tail));
                pose.WpWorldRot=CuttingArc(cut.Lead.WpWorldRot,cut.Hit.WpWorldRot,cut.Through.WpWorldRot,t,c,c*0.4f,cut.Tail);
                pose.FarHandPos.x=CuttingArc(cut.Lead.FarHandPos.x,cut.Hit.FarHandPos.x,cut.Through.FarHandPos.x,t,c,c*0.4f,cut.Tail);
                pose.FarHandPos.y=CuttingArc(cut.Lead.FarHandPos.y,cut.Hit.FarHandPos.y,cut.Through.FarHandPos.y,t,c,c*0.4f,cut.Tail);
            }
            else pose=BodyPose.Lerp(cut.Through,cut.Guard,Beat(t,c+cut.Tail,cut.Recover));
            float land = Beat(t, 0f, c * 0.83f);
            pose.FootFarPos = Vector2.Lerp(_strikeEntry.FootFarPos,_strikeFar,land);
            pose.FootNearPos = Vector2.Lerp(_strikeEntry.FootNearPos,_strikeNear,land);
            float travel = _farSupports ? _strikeNear.x - _strikeEntry.FootNearPos.x : _strikeFar.x - _strikeEntry.FootFarPos.x;
            float lift = Mathf.Min(0.035f, Mathf.Abs(travel) * 0.25f) * 4f * land * (1f-land);
            if (_farSupports) pose.FootNearPos.y += lift;
            else pose.FootFarPos.y += lift;
            pose.FootFarRot = Mathf.Lerp(_strikeEntry.FootFarRot,0f,land);
            pose.FootNearRot = Mathf.Lerp(_strikeEntry.FootNearRot,0f,land);
            trail = t >= c*0.68f && t < c+0.035f;
            inFront = t >= c*0.60f && t < cut.Recover*0.85f;
        }
    }
}
