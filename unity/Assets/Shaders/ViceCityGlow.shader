// NIGHT_LIGHTS_V1: soft additive glow halos around streetlights and neon (the browser game's halo point sprites).
// Each quad's four corners share its centre in POSITION; uv holds the corner (-1..1) and uv2.x the size in metres,
// and the vertex shader spreads the corners out facing the camera. Fades in with _VCNight.
Shader "ViceCity/Glow"
{
    Properties { _Gain ("Gain", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Gain, _VCNight;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (appdata v)
            {
                v2f o;
                float3 vp = UnityObjectToViewPos(v.vertex.xyz);
                float d = -vp.z;
                vp.xy += v.uv * v.uv2.x * 0.5;
                o.pos = mul(UNITY_MATRIX_P, float4(vp, 1));
                float fade = smoothstep(900, 500, d) * smoothstep(0.5, 3, d);
                o.color = v.color.rgb * fade * _VCNight * _Gain;
                o.uv = v.uv;
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                if (r2 > 1) discard;
                float a = (exp(-r2 * 5) * 0.85 + exp(-r2 * 22) * 0.9) * (1 - r2);
                return float4(i.color * a, 1);
            }
            ENDCG
        }
    }
}
