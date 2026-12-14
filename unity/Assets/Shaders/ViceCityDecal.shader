// Blood decals (Gore.cs): a textured quad laid on the ground or a wall, lit, wet and alpha-blended, pulled towards
// the camera a little so it never fights with the surface underneath.
Shader "ViceCity/Decal"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Gloss ("Wetness", Range(0,1)) = .75 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="AlphaTest+20" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" }
        ZWrite Off
        Offset -2, -2
        CGPROGRAM
        #pragma surface surf Standard alpha:fade nolightmap nodynlightmap nodirlightmap noshadow
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color; half _Gloss;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = t.rgb * _Color.rgb;
            o.Smoothness = _Gloss * (.55 + .45 * t.a);
            o.Metallic = 0;
            o.Alpha = t.a * _Color.a;
        }
        ENDCG
    }
}
