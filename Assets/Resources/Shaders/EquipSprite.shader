Shader "ShadowForge/EquipSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
        _FlashAmount ("Flash Amount", Range(0,1)) = 0
        _SheenColor ("Sheen Color", Color) = (1,0.85,0.4,1)
        _SheenIntensity ("Sheen Intensity", Range(0,1)) = 0
        _SheenSpeed ("Sheen Speed", Float) = 1.6
        _HemBend ("Lower garment sway (UV)", Float) = 0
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

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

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
            fixed4 _FlashColor;
            float _FlashAmount;
            fixed4 _SheenColor;
            float _SheenIntensity;
            float _SheenSpeed;
            float _HemBend;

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
                // Chest sheets use a padded full rect. Warp below the sash only;
                // unmodified materials (including UI, rigid plates and skin) have zero bend.
                float2 uv = IN.texcoord;
                float hem = saturate((0.35 - uv.y) / 0.30);
                uv.x -= _HemBend * hem * hem;
                fixed4 c = tex2D(_MainTex, uv) * IN.color;
                // 高阶装备斜向流动扫光
                float diag = IN.texcoord.x * 0.85 + IN.texcoord.y * 0.55;
                float wave = frac(diag - _Time.y * _SheenSpeed * 0.35);
                float band = smoothstep(0.0, 0.09, wave) * (1.0 - smoothstep(0.09, 0.22, wave));
                c.rgb += _SheenColor.rgb * (band * _SheenIntensity * 0.85);
                // 受击/换装瞬间爆闪
                c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
