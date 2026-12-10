// Same ACES filmic curve three.js r128 applies (ACESFilmicToneMapping with toneMappingExposure),
// run as a full-screen pass so Unity's linear HDR output matches the browser game's colours.
Shader "Hidden/ViceCity/Tonemap"
{
    Properties { _MainTex ("Source", 2D) = "white" {} _Exposure ("Exposure", Float) = 1 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;

            float3 RRTAndODTFit(float3 v)
            {
                float3 a = v * (v + 0.0245786) - 0.000090537;
                float3 b = v * (0.983729 * v + 0.4329510) + 0.238081;
                return a / b;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = tex2D(_MainTex, i.uv);
                float3 c = src.rgb * (_Exposure / 0.6);
                const float3x3 inM = float3x3(0.59719, 0.35458, 0.04823,
                                              0.07600, 0.90834, 0.01566,
                                              0.02840, 0.13383, 0.83777);
                const float3x3 outM = float3x3(1.60475, -0.53108, -0.07367,
                                               -0.10208, 1.10813, -0.00605,
                                               -0.00327, -0.07276, 1.07602);
                c = mul(inM, c);
                c = RRTAndODTFit(c);
                c = mul(outM, c);
                return float4(saturate(c), src.a);
            }
            ENDCG
        }
    }
}
