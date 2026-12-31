// Port of the browser game's water ShaderMaterial: animated normals, fresnel sky reflection, sun glint,
// shallow/deep/swamp colours from the exported depth texture, shoreline foam and its own distance fog.
// World positions are converted to the browser game's axes (x flipped) so waves and depth lookups match.
// REFLECTIONS_V1: when PlanarReflection is running, the mirrored city (_VCReflTex) replaces the sky gradient.
Shader "ViceCity/Water"
{
    Properties
    {
        _DepthTex ("Depth (R) swamp (G)", 2D) = "black" {}
        _SkyTop ("Sky top (linear)", Vector) = (0.2, 0.48, 0.9, 0)
        _SkyHor ("Sky horizon (linear)", Vector) = (0.72, 0.86, 0.96, 0)
        _SunDir ("Sun dir (game axes)", Vector) = (0.77, 0.52, 0.37, 0)
        _FogColor ("Fog colour (linear)", Vector) = (0.72, 0.86, 0.96, 0)
        _FogNear ("Fog near", Float) = 300
        _FogFar ("Fog far", Float) = 1600
        _WS ("Half world size", Float) = 8000
        _Night ("Night", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _DepthTex;
            float4 _SkyTop, _SkyHor, _SunDir, _FogColor;
            float _FogNear, _FogFar, _WS, _Night;
            sampler2D _VCReflTex; float4x4 _VCReflVP; float _VCReflOn;   // globals from PlanarReflection
            float4 _VCDuskA; float _VCOvercast;   // globals from Weather

            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };

            v2f vert(float4 v : POSITION)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v).xyz;
                o.pos = UnityWorldToClipPos(w);
                o.wp = float3(-w.x, w.y, w.z);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 wp = i.wp;
                float3 camPos = float3(-_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, _WorldSpaceCameraPos.z);
                float2 uv = wp.xz / (_WS * 2.0) + 0.5;
                uv.y = 1.0 - uv.y;
                float4 dt = tex2D(_DepthTex, uv);
                float d = dt.r, sw = dt.g;
                float2 p = wp.xz;
                float t = _Time.y;
                float2 g = float2(
                    cos(p.x * 0.31 + t * 1.3) * 0.31 + cos((p.x + p.y) * 0.55 + t * 1.9) * 0.28 + cos((p.x - p.y) * 1.3 - t * 2.3) * 0.35 + cos(p.x * 2.7 + p.y * 1.1 + t * 3.1) * 0.12,
                    cos(p.y * 0.23 - t * 1.1) * 0.24 + cos((p.x + p.y) * 0.55 + t * 1.9) * 0.28 - cos((p.x - p.y) * 1.3 - t * 2.3) * 0.35 + cos(p.y * 2.3 - p.x * 0.7 - t * 2.7) * 0.12);
                float3 n = normalize(float3(-g.x * 0.11, 1.0, -g.y * 0.11));
                float3 v = normalize(camPos - wp);
                float fres = pow(1.0 - max(dot(n, v), 0.0), 4.0) * 0.85 + 0.05;
                float3 shallow = lerp(float3(0.12, 0.72, 0.76), float3(0.22, 0.36, 0.2), sw);
                float3 deep = lerp(float3(0.02, 0.17, 0.34), float3(0.08, 0.2, 0.14), sw);
                // COAST_SURF_V1: pale aqua over the sand bar, turquoise, then deep blue
                float3 base = lerp(shallow, deep, smoothstep(0.3, 1.0, d));
                base = lerp(float3(0.42, 0.86, 0.74), base, max(smoothstep(0.02, 0.32, d), sw)) * (1.0 - _Night * 0.82);
                float3 r = reflect(-v, n);
                float3 refl = lerp(_SkyHor.xyz, _SkyTop.xyz, pow(saturate(r.y), 0.5));
                if (_VCReflOn > 0.5)
                {
                    float4 rc = mul(_VCReflVP, float4(-wp.x, wp.y, wp.z, 1.0));
                    float rk = clamp(40.0 / length(camPos - wp), 0.12, 1.0);
                    float2 ruv = rc.xy / rc.w * 0.5 + 0.5 + float2(-n.x, -n.z) * 0.25 * rk;
                    float e = smoothstep(0.0, 0.05, ruv.y) * smoothstep(1.0, 0.95, ruv.y) * smoothstep(0.0, 0.03, ruv.x) * smoothstep(1.0, 0.97, ruv.x);
                    refl = lerp(refl, tex2Dlod(_VCReflTex, float4(ruv, 0, 0)).rgb, e);
                    fres = fres * 0.9 + 0.06;
                }
                float3 col = lerp(base, refl, fres);
                float3 hv = normalize(normalize(_SunDir.xyz) + v);
                col += pow(max(dot(n, hv), 0.0), 220.0) * float3(1.0, 0.9, 0.7) * 2.2 * (1.0 - _Night);
                float foam = smoothstep(0.1 + 0.05 * sin(t * 0.9 + p.x * 0.05 + p.y * 0.04), 0.0, d) * (0.55 + 0.45 * sin(p.x * 0.7 + p.y * 0.55 + t * 2.0 + g.x * 5.0)) * (1.0 - sw * 0.7);
                // breaker lines roll in toward the beach, broken up along the shore
                float crest = pow(max(sin(d * 16.0 + t * 1.6 + sin(p.x * 0.045) * 1.3 + sin(p.y * 0.038) * 1.3), 0.0), 10.0);
                float surf = crest * smoothstep(0.03, 0.14, d) * (1.0 - smoothstep(0.35, 0.85, d)) * (0.65 + 0.35 * sin(p.x * 0.9 + g.y * 4.0) * sin(p.y * 0.8 + g.x * 4.0)) * (1.0 - sw);
                foam = max(foam, surf);
                col = lerp(col, float3(0.95, 0.95, 0.95) * (1.0 - _Night * 0.75), foam * 0.7);
                float a = clamp(max(0.42 + d * 0.7 + fres * 0.3, surf * 0.85), 0.0, 0.96);
                float fd = length(camPos - wp);
                col = lerp(col, _FogColor.xyz, smoothstep(_FogNear, _FogFar, fd));
                // GOLDEN_HOUR_V1: a glittering road of light on the sea, from the shore to the setting sun
                float3 sd = normalize(_SunDir.xyz);
                float golden = smoothstep(-0.07, -0.045, sd.y) * (1.0 - smoothstep(0.15, 0.4, sd.y)) * smoothstep(0.3, 0.7, -sd.z) * (1.0 - _VCOvercast * 0.9);
                float az = max(dot(normalize(-v.xz + 1e-4), normalize(sd.xz + 1e-4)), 0.0);
                float spark = smoothstep(-0.1, 0.9, g.x * 0.7 + g.y * 0.7 + sin(p.x * 1.7 + t * 2.1) * sin(p.y * 1.9 - t * 1.7) * 0.6);
                float3 duskC = _VCDuskA.a > 0 ? _VCDuskA.rgb : float3(1.0, 0.5, 0.22);
                col += lerp(duskC, float3(1.0, 0.85, 0.55), 0.3) * golden * (pow(az, 70.0) * (0.3 + 1.5 * spark) + pow(az, 8.0) * 0.12) * (1.0 - 0.5 * smoothstep(_FogNear, _FogFar, fd));
                return float4(col, a);
            }
            ENDCG
        }
    }
}
