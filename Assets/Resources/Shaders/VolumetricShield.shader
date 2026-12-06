Shader "ShadowForge/VolumetricShield"
{
    Properties
    {
        _MainTex ("Unused Sprite Tex", 2D) = "white" {}
        _BaseColor ("Dome Body Color", Color) = (0.98, 0.72, 0.16, 1.0)
        _RimColor ("Incandescent Rim Color", Color) = (1.0, 0.97, 0.76, 1.0)
        _EdgeDarkColor ("Bright-Arena Ink Contour", Color) = (0.42, 0.18, 0.03, 1.0)
        _HexColor ("Hex Lattice Color", Color) = (1.0, 0.88, 0.42, 1.0)
        _Phase ("Anim Phase", Float) = 0
        _FresnelPow ("Fresnel Power", Range(1.2, 5.0)) = 2.6
        _HexScale ("Hex Density", Range(3.0, 12.0)) = 6.2
        _HitFlash ("Hit Ripple Progress (0=off, 1->0)", Range(0, 1)) = 0
        _HitDir ("Hit Impact UV Offset", Vector) = (0.58, 0.08, 0, 0)
        _LayerMode ("0=BackConcaveShell 1=FrontFresnelDome", Float) = 1
        _AlphaScale ("Global Alpha", Range(0, 1.5)) = 1.0
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+14"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            fixed4 _RimColor;
            fixed4 _EdgeDarkColor;
            fixed4 _HexColor;
            float _Phase;
            float _FresnelPow;
            float _HexScale;
            float _HitFlash;
            float4 _HitDir;
            float _LayerMode;
            float _AlphaScale;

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

            // 精确解析六边形蜂窝距离场（零贴图模糊，任意分辨率与缩放下锐利如矢量！）
            float HexEdgeDistance(float2 p)
            {
                p.x *= 1.1547005; // 2 / sqrt(3)
                float isOdd = fmod(floor(p.x), 2.0);
                // 处理负坐标取模兼容 WebGL GLSL ES 1.0
                isOdd = abs(isOdd);
                p.y += isOdd * 0.5;
                float2 f = frac(p) - 0.5;
                float2 a = abs(f);
                float d = max(a.x * 0.8660254 + a.y * 0.5, a.y);
                return 0.5 - d;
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
                float2 p = i.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 1.0) return fixed4(0, 0, 0, 0);

                float r = sqrt(r2);
                float z = sqrt(max(0.0001, 1.0 - r2));
                float3 N = float3(p.x, p.y, z);

                // 真实薄壁球面菲涅尔（中心几乎完全通透 alpha≈0.015 绝不糊脸，仅在轮廓曲率边缘显露纤薄护体罡气！）
                float steepPow = max(3.2, _FresnelPow);
                float fresnel = pow(saturate(1.0 - z), steepPow);
                float rimFresnel = pow(saturate(1.0 - z), 4.6);
                float outerSoftClip = smoothstep(1.0, 0.962, r);

                // 球面经纬投影细密能量纹（仅沿外环曲率边缘与受击涟漪轻盈显现，彻底杜绝厚重塑料球感！）
                float lon = atan2(p.x, z) * 0.94;
                float lat = asin(clamp(p.y, -0.995, 0.995)) * 0.94;
                float2 sphUv = float2(lon, lat) * (_HexScale * 1.15) + float2(_Phase * 0.36, -_Phase * 0.22);
                float hexD = HexEdgeDistance(sphUv);
                float hexWire = smoothstep(0.085, 0.018, hexD);
                float hexCore = smoothstep(0.045, 0.008, hexD);

                // 缓缓上浮的轻盈灵气波纹
                float scanWave = 0.5 + 0.5 * sin(p.y * 7.0 - _Phase * 3.4 + sin(p.x * 3.2) * 0.5);
                scanWave = pow(scanWave, 4.0);

                // 底部地面轻柔承托光晕
                float groundGlow = smoothstep(-0.58, -0.95, p.y) * smoothstep(0.99, 0.78, r);

                // ---- 层 0：人物背后的极轻薄凹面内壳（只留轮廓浅影，绝不在背后糊一块暗黄实心饼！） ----
                if (_LayerMode < 0.5)
                {
                    float backRim = smoothstep(0.84, 0.975, r) * outerSoftClip;
                    float backFill = (0.025 + 0.10 * fresnel + 0.06 * groundGlow) * outerSoftClip;
                    float backHex = hexWire * (0.04 + 0.14 * rimFresnel) * outerSoftClip;

                    fixed3 col = lerp(_BaseColor.rgb * 0.78, _HexColor.rgb * 0.95, saturate(backRim * 0.65 + backHex * 0.45));
                    float alpha = saturate((backFill + backHex * 0.25 + backRim * 0.24) * _AlphaScale * i.color.a);
                    return fixed4(col, alpha);
                }

                // ---- 层 1：人物前方轻盈纤薄的护体罡气主罩 ----
                // 1) 极细锐利外轮廓（仅 2.5% 宽度，轻描亮底不厚重）+ 纤薄内侧白热光环
                float outerDarkBand = smoothstep(0.952, 0.980, r) * smoothstep(1.0, 0.980, r);
                float hotRimBand = smoothstep(0.875, 0.955, r) * smoothstep(0.990, 0.955, r);

                // 2) 左上纤薄曲面柔光弧（点到为止，不盖住主角头盔与面孔！）
                float3 specDir = normalize(float3(-0.48, 0.64, 0.60));
                float specHighlight = pow(saturate(dot(N, specDir)), 18.0) * smoothstep(0.92, 0.52, r) * (0.35 + 0.65 * fresnel);

                // 3) 实时受击冲击涟漪（受击瞬间才亮起鲜明蜂窝护盾波纹，平时极度通透自然！）
                float hitWave = 0.0;
                float hitCore = 0.0;
                if (_HitFlash > 0.001)
                {
                    float rippleProgress = 1.0 - _HitFlash;
                    float distToHit = length(p - _HitDir.xy);
                    float rippleRadius = rippleProgress * 1.55;
                    hitWave = smoothstep(0.22, 0.0, abs(distToHit - rippleRadius)) * _HitFlash;
                    hitCore = smoothstep(0.48, 0.0, distToHit) * _HitFlash * _HitFlash;
                }

                fixed3 bodyCol = lerp(_BaseColor.rgb, _HexColor.rgb * 1.15, saturate(fresnel * 0.75 + scanWave * 0.22));
                bodyCol = lerp(bodyCol, _RimColor.rgb * 1.24, saturate(hotRimBand * 0.92 + hexCore * (0.18 + 0.62 * rimFresnel)));
                bodyCol = lerp(bodyCol, _EdgeDarkColor.rgb, outerDarkBand * 0.72);
                bodyCol += _RimColor.rgb * (specHighlight * 0.72);
                bodyCol = lerp(bodyCol, fixed3(1.0, 0.99, 0.92), saturate(hitWave * (0.62 + 0.58 * hexWire) + hitCore * 0.80));

                // 精确轻薄通透度：中心 ~0.015（英雄纤毫毕现），蜂窝仅现于边缘与受击时，边缘柔亮不厚重！
                float hexVis = hexWire * (0.04 + 0.42 * rimFresnel + 0.14 * scanWave * fresnel + 0.72 * hitWave);
                float alpha = 0.015
                            + fresnel * 0.24
                            + hotRimBand * 0.44
                            + outerDarkBand * 0.42
                            + hexVis * 0.44
                            + groundGlow * 0.14
                            + specHighlight * 0.36
                            + hitWave * 0.54
                            + hitCore * 0.38;
                alpha = saturate(alpha * outerSoftClip * _AlphaScale * i.color.a);

                return fixed4(bodyCol, alpha);
            }
            ENDCG
        }
    }
}
