Shader "ShadowForge/VfxAdditive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Glow Intensity", Float) = 1.65
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+10"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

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
            fixed4 _Color;
            float _Intensity;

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
                // 双通道编码动漫能量贴图：
                // R = 外焰强度, G = 纯白高爆核心, A = 锐利硬边透明度
                fixed4 tex = tex2D(_MainTex, IN.texcoord);
                fixed3 tint = IN.color.rgb * tex.r;
                // 核心区域拉高至纯白过曝，呈现《无尽宝藏》《鬼灭》级霓虹白芯发光！
                fixed3 col = lerp(tint, fixed3(1.0, 1.0, 1.0), saturate(tex.g * 1.15));
                col *= _Intensity;
                fixed alpha = saturate(tex.a * IN.color.a);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
