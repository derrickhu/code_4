Shader "ShadowForge/Spirit25D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RimColor ("Elemental Rim Color", Color) = (0.45, 0.90, 1.0, 1)
        _RimStrength ("Rim Strength", Range(0, 1.5)) = 0.42
        _SheenColor ("Specular Sheen Color", Color) = (1.0, 0.95, 0.80, 1)
        _SheenIntensity ("Sheen Intensity", Range(0, 1.0)) = 0.24
        _SheenSpeed ("Sheen Speed", Float) = 1.15
        _FlashColor ("Cast Flash Color", Color) = (1, 1, 1, 1)
        _FlashAmount ("Cast Flash Amount", Range(0, 1)) = 0
        _BreathAmp ("Alive Sway Amp", Range(0, 0.02)) = 0.0045
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _RimColor;
            float _RimStrength;
            fixed4 _SheenColor;
            float _SheenIntensity;
            float _SheenSpeed;
            fixed4 _FlashColor;
            float _FlashAmount;
            float _BreathAmp;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Subtle alive fluid breath warp on trailing tails/wings/ribbons
                float2 uv = IN.texcoord;
                float edgeWeight = saturate(length(uv - float2(0.54, 0.52)) * 1.45);
                float wave = sin(_Time.y * 3.1 + uv.y * 7.5 + uv.x * 4.2) * _BreathAmp * edgeWeight;
                uv.x = clamp(uv.x + wave, 0.002, 0.998);
                uv.y = clamp(uv.y + wave * 0.45, 0.002, 0.998);

                fixed4 c = tex2D(_MainTex, uv) * IN.color;
                if (c.a < 0.01) discard;

                // 2.5D Inner-Silhouette Volumetric Rim Light (4-tap alpha boundary probe)
                float2 px = max(_MainTex_TexelSize.xy * 3.0, float2(0.006, 0.006));
                float aUpR = tex2D(_MainTex, saturate(uv + float2(px.x, px.y))).a;
                float aUp  = tex2D(_MainTex, saturate(uv + float2(0.0, px.y * 1.15))).a;
                float aRt  = tex2D(_MainTex, saturate(uv + float2(px.x * 1.15, 0.0))).a;
                float aLt  = tex2D(_MainTex, saturate(uv - float2(px.x, 0.0))).a;

                float keyEdge = saturate(1.0 - min(aUpR, min(aUp, aRt)));
                float backRim = saturate(1.0 - aLt) * 0.55;
                float rimMask = saturate(keyEdge * 0.85 + backRim);
                float pulse = 0.86 + 0.14 * sin(_Time.y * 3.6);
                c.rgb += _RimColor.rgb * (rimMask * _RimStrength * pulse);

                // Subtle 3D volumetric top-right key lift & bottom-left AO depth
                float keyGrad = saturate(uv.x * 0.45 + uv.y * 0.55);
                c.rgb *= lerp(0.94, 1.07, keyGrad);

                // Gentle metallic/crystal diagonal specular sheen sweep
                float diag = uv.x * 0.82 + uv.y * 0.58;
                float sWave = frac(diag - _Time.y * _SheenSpeed * 0.24);
                float band = smoothstep(0.0, 0.07, sWave) * (1.0 - smoothstep(0.07, 0.19, sWave));
                float lum = dot(c.rgb, fixed3(0.3, 0.59, 0.11));
                c.rgb += _SheenColor.rgb * (band * _SheenIntensity * (0.45 + lum * 0.55));

                // Attack / Cast luminous burst
                c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                return c;
            }
            ENDCG
        }
    }
}
