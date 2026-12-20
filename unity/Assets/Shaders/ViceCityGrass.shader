// 3D grass tufts (GrassField), drawn with GPU instancing. Each instance is one tuft of 7 curved blades scaled to its height;
// per-instance colour comes from _Tint (rgb = tip colour, a = random 0..1). Matches js/grass.js in the browser game:
// darker roots, wind sway that grows with height squared, slow gusts, blades lit like the ground on both sides,
// and the tufts shrink into the ground between 55% and 100% of the grass radius (_GrassFar, set by GrassField).
// _GrassPush (xyz, radius) bends blades away from the player or the player's car; blades are shaded rounder at the edges.
Shader "ViceCity/Grass"
{
    Properties
    {
        _Smooth ("Smoothness", Range(0,1)) = 0.38
        _Wind ("Wind", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "UnityCG.cginc"
        float _Smooth, _Wind, _GrassFar, _GrassTime;
        float4 _GrassPush;
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Input { float3 tipCol; float t; float across; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
            float3 root = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
            float h = length(float3(unity_ObjectToWorld[0].y, unity_ObjectToWorld[1].y, unity_ObjectToWorld[2].y));
            float t = v.texcoord.y;
            // shrink into the ground towards the edge of the grass radius
            float fade = 1 - smoothstep(_GrassFar * .55, _GrassFar, distance(root.xz, _WorldSpaceCameraPos.xz));
            v.vertex.y *= fade;
            v.vertex.xz *= lerp(.15, 1, fade);
            // far tufts are sparser, so their blades get wider to keep the ground covered
            v.vertex.xz *= 1 + 1.6 * smoothstep(_GrassFar * .25, _GrassFar * .85, distance(root.xz, _WorldSpaceCameraPos.xz));
            // wind: a slow gust plus two faster waves, bending each blade more towards its tip
            float time = _GrassTime;
            float gust = sin(time * .55 + root.x * .045 + root.z * .03) * .5 + .5;
            float wave = sin(time * 1.7 + root.x * .23 + root.z * .17) * .6 + sin(time * 3.1 + root.x * .61 - root.z * .43 + tint.a * 6.283 + v.texcoord1.y) * .4;
            float bend = t * t * h * fade;
            float3 windDir = normalize(float3(-.82, 0, .57));   // the browser game's wind, with x mirrored for Unity
            // pushed aside by the player / their car
            float2 pd = root.xz - _GrassPush.xz; float pdist = length(pd);
            float pk = (1 - smoothstep(_GrassPush.w * .35, _GrassPush.w, pdist)) * (1 - step(2.5, abs(root.y - _GrassPush.y))) * step(.01, _GrassPush.w);
            float3 off = windDir * bend * _Wind * (.08 + gust * .22 + wave * .12) * (1 - pk);
            off.xz += pd / max(pdist, .001) * pk * bend * 1.15;
            off.y -= bend * (.12 * (tint.a + gust * _Wind) + .5 * pk);
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, off);
            o.tipCol = tint.rgb * (.9 + .2 * frac(v.texcoord1.y * 1.7 + tint.a));
            o.t = t;
            o.across = v.texcoord.x;
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // the same normal on both faces: blades are lit like the top of the blade, never black from behind
            float edge = abs(IN.across) * 2;   // rounded blade: darker edges, a faint lighter midrib
            o.Albedo = lerp(IN.tipCol * .34, IN.tipCol, smoothstep(0, .8, IN.t)) * (.8 + .2 * (1 - edge * edge) + .06 * (1 - smoothstep(0, .18, edge)));
            o.Emission = o.Albedo * smoothstep(.4, 1, IN.t) * .09;   // light through the tips
            o.Smoothness = _Smooth;
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
