// NIGHT_LIGHTS_V1: neon tubes and lit signs (the browser game's MeshBasicMaterial, toneMapped:false). Unlit colour
// from the vertex colours, base colour and texture; at night saturated colours are pushed above 1 so the bloom in
// the tone-mapping pass turns them into glowing neon, while white sign faces stay readable.
Shader "ViceCity/Neon"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Boost ("Night boost", Float) = 2.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float4 _Color; float _Boost;
            float _VCNight;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = TRANSFORM_TEX(v.uv, _MainTex); UNITY_TRANSFER_FOG(o, o.pos); return o; }
            float4 frag (v2f i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb * _Color.rgb * i.color.rgb;
                float sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b));
                c *= 1 + _VCNight * _Boost * saturate(sat * 2.2);
                float4 o = float4(c, 1);
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
}
