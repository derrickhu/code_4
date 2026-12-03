Shader "ShadowForge/StageLayerGrade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Renderer Tint", Color) = (1,1,1,1)
        _SatScale ("Saturation Scale", Range(0, 1.5)) = 0.78
        _GradeTint ("Cool/Warm Grade Tint", Color) = (0.86, 0.90, 0.88, 1)
        _MistColor ("Atmospheric Mist Color", Color) = (0.86, 0.91, 0.94, 1)
        _MistAmount ("Atmospheric Mist Amount", Range(0, 0.6)) = 0.0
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
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _SatScale;
            fixed4 _GradeTint;
            fixed4 _MistColor;
            float _MistAmount;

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

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texCol = tex2D(_MainTex, i.uv) * i.color;
                // 非破坏式冷暖与饱和度分层（压低 L0/L1 饱和度并微调冷调，让前景主角与技能瞬间跳出）
                float luma = dot(texCol.rgb, fixed3(0.299, 0.587, 0.114));
                fixed3 graded = lerp(fixed3(luma, luma, luma), texCol.rgb, _SatScale) * _GradeTint.rgb;
                // 远景/中景轻冷烟岚空气透视，拉出空间纵深
                graded = lerp(graded, _MistColor.rgb, _MistAmount);
                return fixed4(graded, texCol.a);
            }
            ENDCG
        }
    }
}
