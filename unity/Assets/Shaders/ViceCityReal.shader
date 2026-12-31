// Realistic world surface: keeps the exported colour/texture of every building, road and tile (glTF base colour
// x vertex colour) and layers photographic detail on top, projected in world space so it needs no UVs or tangents:
//   ground (up-facing): asphalt colour/normal/roughness (ambientCG Asphalt026C, CC0), dried and wet patches
//   walls: concrete micro-detail (ambientCG Concrete044B, CC0); dark/blue-ish facade pixels become glossy glass,
//          recessed behind relief derived from the facade texture (BUILDING_DETAIL_V1)
// Lit by Unity's Standard BRDF, so it picks up the HDR sky ambient and the reflection probe.
// REFLECTIONS_V1: near street level the mirrored city from PlanarReflection (_VCReflTex) replaces the probe in the
// specular term of up-facing ground, as much as the surface is glossy (wet asphalt, puddles), so the Fresnel and
// roughness of the Standard BRDF still decide how much shows.
Shader "ViceCity/Real"
{
    Properties
    {
        _MainTex ("Base colour", 2D) = "white" {}
        _Color ("Base colour factor", Color) = (1,1,1,1)
        _ST ("Base texture scale/offset", Vector) = (1,1,0,0)
        _Rot ("Base texture rotation", Vector) = (0,0,0,0)
        _Rough ("Roughness", Range(0,1)) = 1
        _Metal ("Metallic", Range(0,1)) = 0
        _EmisTex ("Emission", 2D) = "white" {}
        _Emis ("Emission factor", Color) = (0,0,0,0)
        _GroundCol ("Ground detail colour", 2D) = "gray" {}
        _GroundNrm ("Ground detail normal (GL)", 2D) = "bump" {}
        _GroundRgh ("Ground detail roughness", 2D) = "white" {}
        _WallCol ("Wall detail colour", 2D) = "gray" {}
        _WallNrm ("Wall detail normal (GL)", 2D) = "bump" {}
        _Wet ("Wetness", Range(0,1)) = 0.55
        _Detail ("Detail strength", Range(0,1)) = 1
        _Cull ("Cull", Float) = 2
        _HasTex ("Has base texture", Float) = 0
        _Surf ("Surface (0 guess, 1 asphalt, 2 plaster, 3 rock/sand, 4 glass, 5 palm fronds, 0.25 plain scenery)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf StandardVC fullforwardshadows vertex:vert addshadow
        #pragma target 3.5
        #include "UnityCG.cginc"
        #include "UnityPBSLighting.cginc"

        // Standard surface output plus the mirror colour and how much of the probe it replaces
        struct SurfaceOutputVC
        {
            fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
            half3 ReflCol; half ReflW;
        };
        SurfaceOutputStandard VCStd(SurfaceOutputVC s)
        {
            SurfaceOutputStandard o;
            o.Albedo = s.Albedo; o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic;
            o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha;
            return o;
        }
        inline half4 LightingStandardVC(SurfaceOutputVC s, float3 viewDir, UnityGI gi) { return LightingStandard(VCStd(s), viewDir, gi); }
        inline void LightingStandardVC_GI(SurfaceOutputVC s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(VCStd(s), data, gi);
            gi.indirect.specular = lerp(gi.indirect.specular, s.ReflCol, s.ReflW);
        }
        sampler2D _VCReflTex; float4x4 _VCReflVP; float _VCReflOn;   // globals from PlanarReflection

        sampler2D _MainTex, _EmisTex, _GroundCol, _GroundNrm, _GroundRgh, _WallCol, _WallNrm;
        float4 _Color, _ST, _Emis; float4 _Rot;
        float4 _MainTex_TexelSize;
        float _Rough, _Metal, _Wet, _Detail, _Surf;
        float _VCWet;   // global, from Weather.cs: 0 dry .. 1 soaked
        float _VCHidePalms;
        float _VCHideTrees;   // global, set by TreeField once the high-quality oaks, pines and cypresses are planted
        float _VCNight;       // global night amount (Realism day/night cycle)
        float _VCLightsOff;   // NIGHT_LIGHTS_V1: share of lit windows switched off in the small hours (NightLights)
        float _HasTex;        // material has a base texture (facades): its dark / blue texels are windows   // global, set by PalmField once the realistic palms are planted

        struct Input
        {
            float2 baseUV;    // not "uv...": surface shaders overwrite Input fields named uv<Texture>
            float3 worldPos;
            float4 frame;     // xyz: world tangent used for the planar projection, w: 1 ground / 0 wall
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // hide the browser game's baked palms (PalmField draws realistic ones in the same spots): trunk vertices
            // carry the palm trunk's two exact colours, frond vertices are the green ones of the palm material (5)
            float3 vc = v.color.rgb;
            float3 dA = abs(vc - float3(0.45, 0.33, 0.22)), dB = abs(vc - float3(0.509, 0.373, 0.249));
            bool trunk = max(dA.x, max(dA.y, dA.z)) < 0.012 || max(dB.x, max(dB.y, dB.z)) < 0.012;
            bool frond = _Surf > 4.5 && _Surf < 5.5 && vc.g > 1.4 * vc.r;
            if (_VCHidePalms > 0.5 && (trunk || frond)) v.vertex = float4(0, 0, 0, 1);
            // hide the old baked oaks, pines and cypresses (TreeField draws new ones in the same spots): their trunks have
            // exact colours, their crowns fixed blue values with red/green in the old random ranges, the moss one colour
            if (_VCHideTrees > 0.5)
            {
                float3 t1 = abs(vc - float3(0.34, 0.26, 0.18)), t2 = abs(vc - float3(0.30, 0.22, 0.15)), t3 = abs(vc - float3(0.40, 0.34, 0.27)),
                       t4 = abs(vc - float3(0.36, 0.30, 0.24)), t5 = abs(vc - float3(0.62, 0.68, 0.52));
                const float e = 0.012;
                bool plainSurf = _Surf > 0.2 && _Surf < 0.3, palmSurf = _Surf > 4.5 && _Surf < 5.5;
                bool oldTrunk = plainSurf && (max(t1.x, max(t1.y, t1.z)) < e || max(t2.x, max(t2.y, t2.z)) < e || max(t3.x, max(t3.y, t3.z)) < e
                             || max(t4.x, max(t4.y, t4.z)) < e) || palmSurf && max(t5.x, max(t5.y, t5.z)) < e;
                bool oakLeaf = plainSurf && abs(vc.b - 0.14) < e && vc.r > 0.155 && vc.r < 0.285 && vc.g > 0.395 && vc.g < 0.555;
                bool pineLeaf = plainSurf && abs(vc.b - 0.14) < e && vc.r > 0.095 && vc.r < 0.145 && vc.g > 0.265 && vc.g < 0.355;
                bool cypLeaf = plainSurf && abs(vc.b - 0.22) < e && vc.r > 0.195 && vc.r < 0.265 && vc.g > 0.335 && vc.g < 0.425;
                if (oldTrunk || oakLeaf || pineLeaf || cypLeaf) v.vertex = float4(0, 0, 0, 1);
            }
            float2 uv = v.texcoord.xy;
            o.baseUV = float2(uv.x * _ST.x + uv.y * _Rot.y, uv.x * _Rot.x + uv.y * _ST.y) + _ST.zw;
            float3 wn = normalize(UnityObjectToWorldNormal(v.normal));
            float ground = wn.y > 0.7 ? 1 : 0;
            // ground: tangent +X, bitangent +Z ; walls: tangent horizontal along the wall, bitangent up
            float3 side = cross(float3(0, 1, 0), wn);
            float3 wt = ground > 0.5 ? float3(1, 0, 0) : (dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0));
            float w = ground > 0.5 ? -1 : 1;
            o.frame = float4(wt, ground);
            v.tangent = float4(normalize(mul((float3x3)unity_WorldToObject, wt)), w * unity_WorldTransformParams.w);
        }

        float3 UnpackGL(float4 c) { float3 n; n.xy = c.xy * 2 - 1; n.z = sqrt(saturate(1 - dot(n.xy, n.xy))); return n; }
        float Lum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
        // BUILDING_DETAIL_V1: facade relief from the facade texture itself (same rule as js/building-detail.js):
        // window glass (blue-ish or dark texels) sits recessed behind its frames, walls stand proud
        float FacadeH(float2 uv, float2 dx, float2 dy)
        {
            float3 c = tex2Dgrad(_MainTex, uv, dx, dy).rgb;
            float l = Lum(c);
            float glass = saturate(max(saturate((c.b - max(c.r, c.g)) * 8) * step(l, 0.45), saturate((0.05 - l) * 25)));
            return lerp(0.6 + 0.4 * saturate(l * 2.2), 0.05, glass);
        }

        void surf(Input IN, inout SurfaceOutputVC o)
        {
            // derivatives up front (outside any branch) for the facade relief below
            float2 uvDx = ddx(IN.baseUV), uvDy = ddy(IN.baseUV);
            float tAlong = dot(IN.worldPos, IN.frame.xyz);
            float tDx = ddx(tAlong), tDy = ddy(tAlong), yDx = ddx(IN.worldPos.y), yDy = ddy(IN.worldPos.y);
            float4 base = tex2D(_MainTex, IN.baseUV) * _Color * IN.color;
            float3 albedo = base.rgb;
            float3 p = IN.worldPos;
            float ground = IN.frame.w;
            float2 puv = ground > 0.5 ? p.xz : float2(dot(p, IN.frame.xyz), p.y);

            float lum = Lum(albedo);
            float sat = max(albedo.r, max(albedo.g, albedo.b)) - min(albedo.r, min(albedo.g, albedo.b));
            float grey = saturate(1 - sat * 6);                 // grass, sand and paint keep their colour
            float natural = _Surf > 2.5 && _Surf < 3.5 ? 1 : 0;  // rock / sand: no puddles, softer detail
            if (_Surf > 0.5 && _Surf < 1.5) grey = 1;          // tagged asphalt always gets the road treatment
            float wet = saturate(max(_Wet * 0.35, _VCWet)) * (1 - natural);
            float3 nrm = float3(0, 0, 1);
            float smooth = 1 - _Rough;
            float metal = _Metal;
            float3 nightGlow = 0;
            float3 reflCol = 0; float reflW = 0;

            if (ground > 0.5)
            {
                float2 uvA = puv * 0.19, uvB = puv * 0.043 + 0.37;
                float3 dc = (tex2D(_GroundCol, uvA).rgb + tex2D(_GroundCol, uvB).rgb) * 0.5;
                float dl = Lum(dc) / 0.16;                      // ambientCG asphalt averages ~0.16 linear
                float k = _Detail * (0.35 + 0.55 * grey);
                albedo *= lerp(1, clamp(dl, 0.55, 1.6), k);
                nrm = normalize(lerp(float3(0, 0, 1), UnpackGL(tex2D(_GroundNrm, uvA)), 0.75 * k));
                float r = tex2D(_GroundRgh, uvA).r;
                smooth = lerp(smooth, 1 - r, k);
                // puddles: low-frequency mask from the roughness map, only on grey hard surfaces
                float m = tex2D(_GroundRgh, puv * 0.011 + 0.21).r;
                float puddle = smoothstep(0.52, 0.6, m) * grey * wet;
                float damp = grey * wet * 0.5;
                albedo *= 1 - 0.35 * max(puddle, damp);
                smooth = max(smooth, lerp(damp * 0.75, 0.95, puddle));
                nrm = normalize(lerp(nrm, float3(0, 0, 1), puddle));
                // COAST_SURF_V1: wind ripples on dry sand and a darker wet strip along the waterline (water is at -0.35)
                float beach = smoothstep(0.02, 0.1, albedo.r - albedo.g) * step(albedo.b, albedo.g) * (1 - smoothstep(0.35, 2.15, p.y));
                float wetSand = beach * (1 - smoothstep(-0.21, -0.05, p.y + 0.025 * sin(p.x * 0.21) * sin(p.z * 0.17)));
                albedo *= (1 + 0.07 * sin(p.x * -2.3 + sin(p.z * 0.7) * 2 + p.z * 0.9) * beach * (1 - wetSand))
                          * lerp(float3(1, 1, 1), float3(0.42, 0.37, 0.33), wetSand);
                smooth = lerp(smooth, 0.6, wetSand);
                // REFLECTIONS_V1: the mirror, blurred by roughness, faded off street level and at the picture's edges
                if (_VCReflOn > 0.5)
                {
                    float rough = 1 - saturate(smooth);
                    float4 rc = mul(_VCReflVP, float4(p, 1));
                    float2 ruv = rc.xy / rc.w * 0.5 + 0.5 + nrm.xy * 0.05 * (1 - rough) * (1 - rough);
                    ruv += float2(sin(p.x * 9 + _Time.y * 7), cos(p.z * 8 - _Time.y * 6)) * 0.0025 * wet * puddle;   // rain rings
                    float edge = smoothstep(0, 0.04, ruv.y) * smoothstep(1, 0.96, ruv.y) * smoothstep(0, 0.03, ruv.x) * smoothstep(1, 0.97, ruv.x);
                    reflCol = tex2Dlod(_VCReflTex, float4(ruv, 0, rough * 7)).rgb;
                    reflW = (1 - smoothstep(0.6, 1.8, abs(p.y))) * edge * smoothstep(0.85, 0.3, rough);
                }
            }
            else
            {
                float2 uvW = puv * 0.33;
                float3 dc = tex2D(_WallCol, uvW).rgb;
                float dl = Lum(dc) / 0.45;
                float k = _Detail * 0.45;
                albedo *= lerp(1, clamp(dl, 0.7, 1.3), k);
                nrm = normalize(lerp(float3(0, 0, 1), UnpackGL(tex2D(_WallNrm, uvW)), 0.6 * k));
                // glass: dark or blue-tinted facade pixels (the exported window texels) turn glossy
                // windows: only a dielectric sheen (Fresnel), so the window pattern stays readable
                float blue = saturate((albedo.b - max(albedo.r, albedo.g)) * 6);
                float dark = saturate((0.06 - lum) * 18);
                float glass = (_Surf > 3.5 && _Surf < 4.5) ? 1 : saturate(max(blue, dark)) * saturate(1 - sat * 1.5 + blue) * (_Surf > 0.5 ? 0 : 1);
                smooth = lerp(smooth, 0.86, glass);
                nrm = normalize(lerp(nrm, float3(0, 0, 1), glass));
                // BUILDING_DETAIL_V1: textured facades get relief: recessed windows with lit and shadowed frames.
                // The texture's u can run either way along the wall (game x is flipped), so its sign is measured
                // against the wall tangent from the screen-space derivatives.
                if (_HasTex > 0.5 && natural < 0.5)
                {
                    float2 ts = _MainTex_TexelSize.xy * 1.5;
                    float hL = FacadeH(IN.baseUV - float2(ts.x, 0), uvDx, uvDy), hR = FacadeH(IN.baseUV + float2(ts.x, 0), uvDx, uvDy);
                    float hD = FacadeH(IN.baseUV - float2(0, ts.y), uvDx, uvDy), hU = FacadeH(IN.baseUV + float2(0, ts.y), uvDx, uvDy);
                    float su = (uvDx.x * tDx + uvDy.x * tDy) < 0 ? -1 : 1;
                    float sv = (uvDx.y * yDx + uvDy.y * yDy) < 0 ? -1 : 1;
                    // fade the relief out where the texture is minified a lot (far away), so it never shimmers
                    float texels = max(length(uvDx * _MainTex_TexelSize.zw), length(uvDy * _MainTex_TexelSize.zw));
                    float k = 2.2 * saturate(2.5 - texels) * _Detail;
                    float3 fb = normalize(float3(-(hR - hL) * su * k, -(hU - hD) * sv * k, 1));
                    nrm = normalize(float3(nrm.xy + fb.xy, nrm.z * fb.z));
                }
                // night: about half the windows of textured facades light up (one window per 1/4 texture cell)
                if (_VCNight > 0.01 && _HasTex > 0.5)
                {
                    float win = saturate(max(blue, saturate((0.3 - lum) * 5))) * (1 - natural);
                    float2 cell = floor(IN.baseUV * 4.0 + 0.0005) + floor(IN.worldPos.xz / 37.0) * 13.0;
                    float r = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                    float3 warm = lerp(float3(1.0, 0.72, 0.42), float3(0.75, 0.85, 1.0), step(0.85, r));
                    // NIGHT_LIGHTS_V1: brighter, each window its own brightness, some switch off late at night
                    float lit = step(0.5, r) * step(_VCLightsOff, frac(r * 13.17));
                    nightGlow = warm * win * lit * _VCNight * 2.6 * lerp(0.6, 1.4, frac(r * 7.31));
                }
            }

            o.Albedo = albedo;
            o.Normal = nrm;
            o.Smoothness = saturate(smooth);
            o.Metallic = metal;
            o.Occlusion = 1;
            o.ReflCol = reflCol;
            o.ReflW = reflW;
            // baked lamps and signs: dim by day, and never so bright that the bloom turns them into white blobs
            o.Emission = min(tex2D(_EmisTex, IN.baseUV).rgb * _Emis.rgb, 0.9) * lerp(0.35, 1.0, _VCNight) + nightGlow;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
