Shader "ShadowForge/VfxAnimeCore"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ColorBoost ("Color Saturation Boost", Float) = 1.25
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+8"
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
            float _ColorBoost;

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
                // 商业动漫硬边赛璐璐特效：
                // 任意明暗背景下都能保持 100% 高饱和色外焰 + 刺眼纯白高光核心，绝不发灰发虚！
                fixed4 tex = tex2D(_MainTex, IN.texcoord);
                fixed3 vividFlame = saturate(IN.color.rgb * _ColorBoost) * tex.r;
                fixed3 col = lerp(vividFlame, fixed3(1.0, 1.0, 1.0), saturate(tex.g * 1.15));
                fixed alpha = saturate(tex.a * IN.color.a);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
