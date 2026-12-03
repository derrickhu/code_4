Shader "ShadowForge/InkBlade"
{
    Properties {
        [PerRendererData] _MainTex ("Ink sheet", 2D) = "white" {}
        _Element ("Blade pigment", Color) = (0,0.82,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend One OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Element;
            struct V {float4 p:POSITION; float2 uv:TEXCOORD0; fixed4 tint:COLOR;};
            struct F {float4 p:SV_POSITION; float2 uv:TEXCOORD0; fixed4 tint:COLOR;};
            F vert(V v) { F o; o.p=UnityObjectToClipPos(v.p); o.uv=v.uv; o.tint=v.tint; return o; }
            fixed4 frag(F i):SV_Target {
                fixed4 c=tex2D(_MainTex,i.uv);
                half low=min(c.r,min(c.g,c.b)), high=max(c.r,max(c.g,c.b));
                half chroma=high-low;
                c.rgb=lerp(c.rgb,low+chroma*_Element.rgb,smoothstep(0.02,0.18,chroma));
                c*=i.tint;
                c.rgb*=c.a;
                return c;
            }
            ENDCG
        }
    }
}
