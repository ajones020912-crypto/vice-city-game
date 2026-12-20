// Realistic palms (PalmField): instanced, alpha-cut fronds lit from both sides, gentle wind sway.
// Sway: the trunk bends with height (object y), fronds flutter with distance along the frond (uv.x) and their tip.
Shader "ViceCity/Foliage"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Color ("Colour factor", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        _Smooth ("Smoothness", Range(0,1)) = 0.25
        _Frond ("Frond (1) or trunk (0)", Float) = 0
        _Translucency ("Back light", Range(0,1)) = 0.35
        _VCol ("Use vertex colour (TreeField crown shading)", Float) = 0
        _UVFlutter ("Flutter along uv.x (palm fronds) or with height (trees)", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 300
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow alphatest:_Cutoff
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "UnityCG.cginc"
        sampler2D _MainTex, _BumpMap;
        float4 _Color;
        float _Smooth, _Frond, _Translucency, _VCol, _UVFlutter;
        struct Input { float2 uv_MainTex; float facing : VFACE; float4 color : COLOR; };
        void vert(inout appdata_full v)
        {
            float3 wpos = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
            float ph = dot(wpos.xz, float2(0.13, 0.071));
            float t = _Time.y;
            float h = saturate(v.vertex.y / 7.5), h2 = h * h;
            // wind (same as the browser game's trees): a sea breeze with gusts rolling across the map; the tree leans
            // downwind and rocks with height^2. Unity x is the game's x mirrored, so the breeze is (-0.8, -0.6) here.
            float3 wdir = normalize(mul((float3x3)unity_WorldToObject, float3(-0.8, 0, -0.6)));
            float roll = dot(wpos.xz, float2(-0.8, -0.6)) * 0.018 - t * 0.9;
            float gust = 0.35 + 0.65 * smoothstep(-0.2, 1, sin(roll) * 0.6 + sin(roll * 0.37 + 1.7) * 0.4);
            float rock = sin(t * 1.6 + ph) * 0.55 + sin(t * 2.9 + ph * 1.7) * 0.2;
            float2 side = float2(-wdir.z, wdir.x);
            float2 sway = wdir.xz * (0.1 + 0.32 * gust + 0.14 * gust * rock) * h2 + side * sin(t * 1.2 + ph * 2.1) * 0.06 * gust * h2;
            v.vertex.xz += sway; v.vertex.y -= length(sway) * 0.12;
            if (_Frond > 0.5)
            {
                float u = _UVFlutter > 0.5 ? v.texcoord.x : h * 0.6;  // palm: 0 at the crown, 1 at the frond tip; trees: height
                float flutter = (sin(t * 3.1 + ph * 3 + u * 4) * 0.06 * u * u + sin(t * 7.3 + ph * 5 + u * 9) * 0.015 * u) * (0.6 + 1.6 * gust);
                v.vertex.y += flutter;
                v.vertex.xz += v.normal.xz * flutter * 0.5;
            }
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            c.rgb *= lerp(float3(1, 1, 1), IN.color.rgb, _VCol);
            o.Albedo = c.rgb;
            o.Alpha = c.a;
            float3 n = _Frond > 0.5 ? float3(0, 0, 1) : UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            n.z *= IN.facing > 0 ? 1 : -1;   // back faces of the double-sided fronds
            o.Normal = n;
            o.Smoothness = _Smooth;
            o.Metallic = 0;
            // cheap translucency: leaves glow a little when the sun is behind them
            if (_Frond > 0.5) o.Emission = c.rgb * _Translucency * 0.25 * saturate(dot(-_WorldSpaceLightPos0.xyz, float3(0, 1, 0)) + 0.6);
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
