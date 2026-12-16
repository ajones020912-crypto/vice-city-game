// 3D grass tufts (GrassField), drawn with GPU instancing. Each instance is one tuft of 5 blades scaled to its height;
// per-instance colour comes from _Tint (rgb = tip colour, a = random 0..1). Matches js/grass.js in the browser game:
// darker roots, wind sway that grows with height squared, slow gusts, blades lit like the ground on both sides,
// and the tufts shrink into the ground between 55% and 100% of the grass radius (_GrassFar, set by GrassField).
Shader "ViceCity/Grass"
{
    Properties
    {
        _Smooth ("Smoothness", Range(0,1)) = 0.18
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
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Input { float3 tipCol; float t; };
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
            // wind: a slow gust plus two faster waves, bending each blade more towards its tip
            float time = _GrassTime;
            float gust = sin(time * .55 + root.x * .045 + root.z * .03) * .5 + .5;
            float wave = sin(time * 1.7 + root.x * .23 + root.z * .17) * .6 + sin(time * 3.1 + root.x * .61 - root.z * .43 + tint.a * 6.283 + v.texcoord1.y) * .4;
            float bend = t * t * h * fade;
            float3 windDir = normalize(float3(-.82, 0, .57));   // the browser game's wind, with x mirrored for Unity
            float3 off = windDir * bend * _Wind * (.08 + gust * .22 + wave * .12);
            off.y -= bend * .12 * (tint.a + gust * _Wind);
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, off);
            o.tipCol = tint.rgb;
            o.t = t;
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // the same normal on both faces: blades are lit like the top of the blade, never black from behind
            o.Albedo = lerp(IN.tipCol * .38, IN.tipCol, smoothstep(0, .85, IN.t));
            o.Emission = o.Albedo * smoothstep(.45, 1, IN.t) * .07;   // a little light through the tips
            o.Smoothness = _Smooth;
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
