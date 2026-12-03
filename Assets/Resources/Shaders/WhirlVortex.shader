Shader "ShadowForge/WhirlVortex"
{
    Properties
    {
        _Color ("Main Energy Color", Color) = (0.06, 0.84, 0.96, 1.0)
        _AccentColor ("Contrast Accent Flame", Color) = (1.0, 0.48, 0.10, 1.0)
        _CoreColor ("Hot Core Color", Color) = (1.0, 0.99, 0.94, 1.0)
        _DeepColor ("Deep Ink Shadow", Color) = (0.05, 0.14, 0.28, 1.0)
        _Phase ("Spin Phase", Float) = 0
        _Power ("Vortex Power", Range(0, 1)) = 1
        _Mode ("0=InkUnderlay 1=EnergyFunnel 2=WhipRibbon", Float) = 1
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+12"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _AccentColor;
            fixed4 _CoreColor;
            fixed4 _DeepColor;
            float _Phase;
            float _Power;
            float _Mode;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;
            };

            float hash21p(float2 p, float periodX)
            {
                p.x = p.x - floor(p.x / periodX) * periodX;
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoiseP(float2 p, float periodX)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21p(i, periodX);
                float b = hash21p(i + float2(1.0, 0.0), periodX);
                float c = hash21p(i + float2(0.0, 1.0), periodX);
                float d = hash21p(i + float2(1.0, 1.0), periodX);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;
                float power = saturate(_Power);

                // ---- 模式 2：双色冷暖交缠离心大风刃（i.color.r: 0=主冷风刃, 1=异色温炽焰副刃！） ----
                if (_Mode > 1.5)
                {
                    float isAccent = i.color.r;
                    float across = abs(v - 0.5) * 2.0;

                    float streak1 = vnoiseP(float2(u * 5.0 - _Phase * 1.25, v * 6.5), 12.0);
                    float streak2 = vnoiseP(float2(u * 14.0 - _Phase * 2.55, v * 12.0 + 2.3), 24.0);
                    float tailSplit = lerp(0.56, 0.08, smoothstep(0.0, 0.65, u));
                    float wisps = smoothstep(tailSplit, tailSplit + 0.34, streak1 * 0.6 + streak2 * 0.4);

                    float edgeNoise = (streak1 - 0.5) * 0.36 + (streak2 - 0.5) * 0.16;
                    float lenFade = smoothstep(0.0, 0.32, u) * smoothstep(1.0, 0.85, u);
                    float body = smoothstep(1.0, 0.18, across + edgeNoise) * lenFade * lerp(0.45, 1.0, wisps);

                    // 偏上沿细锐高能刃口 + 下沿墨韵立体阴影边
                    float bladeLine = smoothstep(0.34, 0.0, abs(v - 0.57) * 2.6 + (streak2 - 0.5) * 0.22) * lenFade;
                    float rimDark = smoothstep(0.55, 0.96, 1.0 - v);

                    // 冷风主刃：深玄青底 -> 高饱和琉璃主色 -> 冰白刃锋，并在刃尾抹上一缕暖焰微光！
                    fixed3 mainCol = lerp(_Color.rgb * 1.16, _DeepColor.rgb * 1.25, rimDark * 0.52);
                    mainCol = lerp(mainCol, _AccentColor.rgb * 1.10, smoothstep(0.55, 0.0, u) * streak2 * 0.35);
                    mainCol = lerp(mainCol, _CoreColor.rgb * 1.42, saturate(bladeLine * 1.32));

                    // 炽焰副火刃（墨火点睛灵魂！）：高饱和朱砂红边 -> 炽烈鎏金橙火体 -> 烫金白热火芯（零发灰发褐！）
                    fixed3 accentDeep = fixed3(0.92, 0.20, 0.06);
                    fixed3 accentHot = lerp(_AccentColor.rgb, fixed3(1.0, 0.99, 0.84), 0.86);
                    fixed3 accentCol = lerp(_AccentColor.rgb * 1.32, accentDeep, rimDark * 0.42);
                    accentCol = lerp(accentCol, accentHot * 1.55, saturate(bladeLine * 1.42 + streak2 * 0.28));

                    fixed3 col = lerp(mainCol, accentCol, isAccent);
                    float alpha = saturate((body * 0.92 + bladeLine * 0.56) * power * i.color.a);
                    return fixed4(col, alpha);
                }

                // ---- 模式 0 & 1：东方水墨 × 冷暖三色分层 3D 龙卷风主体 ----
                float spinA = _Phase * 0.62;
                float spinB = _Phase * 1.08;

                // 宽阔气云 + 高速拉丝风纹 + 反向螺旋火脉（创造真正有层次的冷暖动态对比！）
                float2 p1 = float2((u + v * 1.15) * 6.0 - spinA * 2.0, v * 5.5 - _Phase * 0.28);
                float n1 = vnoiseP(p1, 6.0);

                float2 p2 = float2((u + v * 1.95) * 14.0 - spinB * 2.8, v * 15.0 - _Phase * 0.48);
                float n2 = vnoiseP(p2, 14.0);

                // 细锐流火脉络（在冷调风体中游走的暖金/朱砂火纹！）
                float2 pFire = float2((u + v * 1.55) * 10.0 - _Phase * 1.55, v * 9.5 - _Phase * 0.62);
                float nFire = vnoiseP(pFire, 10.0);

                // 4 层错落翻涌的螺旋气盘亮带
                float spiralPhase = (v * 3.8 + u * 1.5 - _Phase * 0.42) * 6.2831853 + (n1 - 0.5) * 3.0;
                float bands = 0.5 + 0.5 * sin(spiralPhase);
                float sharpRibs = pow(saturate(bands), 2.8);

                // 顶部浪花撕裂边 + 底部柔和锚入草皮
                float topTear = smoothstep(1.0, 0.66 + (n1 - 0.5) * 0.22, v);
                float botFade = smoothstep(0.0, 0.16, v);
                float env = topTear * botFade * i.color.a * power;

                float mist = saturate(0.24 + n1 * 0.44 + bands * 0.34);
                float streaks = smoothstep(0.46, 0.88, n1 * 0.34 + n2 * 0.42 + sharpRibs * 0.56);
                float hotEdge = smoothstep(0.76, 0.97, sharpRibs * 0.62 + n2 * 0.58);

                // 模式 0：后半壳玄墨压底（底部浓玄墨 -> 顶部青烟晕散，水墨骨法立住！）
                if (_Mode < 0.5)
                {
                    float inkWeight = lerp(0.92, 0.45, v);
                    float mask = saturate((mist * 0.52 + streaks * 0.50) * env * inkWeight);
                    fixed3 col = lerp(_DeepColor.rgb, _Color.rgb * 0.55, streaks * 0.55 + v * 0.22);
                    return fixed4(col, mask * 0.64);
                }

                // 模式 1：三色分层高能龙卷风体（底部玄青冷深 -> 中段鲜活主色 -> 脊线暖金流火点缀 -> 冰白锐芒！）
                fixed3 heightGrad = lerp(_DeepColor.rgb * 1.55, _Color.rgb * 1.15, smoothstep(0.05, 0.78, v));
                fixed3 energyCol = lerp(heightGrad, _Color.rgb * 1.28, streaks * 0.72);

                // 墨火设计灵魂：沿着螺旋风脊与顶冠浪尖迸发 18%~30% 面积的高饱和对比暖焰丝（克制点缀、冷暖惊艳！）
                float emberRibbon = smoothstep(0.66, 0.92, nFire * 0.62 + sharpRibs * 0.52) * smoothstep(0.18, 0.85, v);
                float sparkDots = smoothstep(0.84, 0.96, vnoiseP(float2(u * 26.0 - _Phase * 3.4, v * 22.0 - _Phase * 1.2), 26.0));
                float accentMask = saturate(emberRibbon * 0.78 + sparkDots * 0.95);
                energyCol = lerp(energyCol, _AccentColor.rgb * 1.38, accentMask * 0.72);

                // 最锐利细白炽锋芒
                energyCol = lerp(energyCol, _CoreColor.rgb * 1.48, saturate(hotEdge * 1.10 + sparkDots * 0.45));

                float energyAlpha = saturate((mist * 0.36 + streaks * 0.62 + hotEdge * 0.46 + emberRibbon * 0.28) * env);
                return fixed4(energyCol, energyAlpha);
            }
            ENDCG
        }
    }
}
