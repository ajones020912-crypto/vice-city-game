// Same ACES filmic curve three.js r128 applies (ACESFilmicToneMapping with toneMappingExposure),
// run as a full-screen pass so Unity's linear HDR output matches the browser game's colours.
Shader "Hidden/ViceCity/Tonemap"
{
    Properties { _MainTex ("Source", 2D) = "white" {} _Exposure ("Exposure", Float) = 1 _BloomTex ("Bloom", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        // 1: bright-pass + 13-tap downsample   2: downsample   3: tent upsample (added onto the larger level)
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex; float4 _MainTex_TexelSize; float _Threshold;
        float3 Down(float2 uv)
        {
            float2 t = _MainTex_TexelSize.xy;
            float3 a = tex2D(_MainTex, uv + t * float2(-1, -1)).rgb + tex2D(_MainTex, uv + t * float2(1, -1)).rgb
                     + tex2D(_MainTex, uv + t * float2(-1, 1)).rgb + tex2D(_MainTex, uv + t * float2(1, 1)).rgb;
            float3 b = tex2D(_MainTex, uv).rgb;
            return a * 0.125 + b * 0.5;
        }
        float4 fragPre(v2f_img i) : SV_Target
        {
            float3 c = Down(i.uv);
            // a few surfaces can hand the bloom NaN / infinite pixels, which spread as black holes inside white halos
            if (any(isnan(c)) || any(isinf(c))) c = 0;
            c = min(c, 6);
            float br = max(c.r, max(c.g, c.b));
            float k = max(0, br - _Threshold) / max(br, 1e-4);
            return float4(c * k, 1);
        }
        float4 fragDown(v2f_img i) : SV_Target { return float4(Down(i.uv), 1); }
        float4 fragUp(v2f_img i) : SV_Target
        {
            float2 t = _MainTex_TexelSize.xy;
            float3 c = tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb
                     + tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb;
            return float4(c * 0.25, 1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _BloomTex;
            float _Exposure, _Bloom, _Grade, _Vignette, _Sharpen;

            float3 RRTAndODTFit(float3 v)
            {
                float3 a = v * (v + 0.0245786) - 0.000090537;
                float3 b = v * (0.983729 * v + 0.4329510) + 0.238081;
                return a / b;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = tex2D(_MainTex, i.uv);
                float3 bl = tex2D(_BloomTex, i.uv).rgb;
                if (any(isnan(src.rgb)) || any(isinf(src.rgb))) src.rgb = 0;
                if (_Sharpen > 0)
                {
                    // contrast-adaptive sharpening (as in the browser game's High/Ultra post): crisper detail after MSAA
                    float2 t = _MainTex_TexelSize.xy;
                    float3 n1 = min(tex2D(_MainTex, i.uv + float2(t.x, 0)).rgb, 16), n2 = min(tex2D(_MainTex, i.uv - float2(t.x, 0)).rgb, 16);
                    float3 n3 = min(tex2D(_MainTex, i.uv + float2(0, t.y)).rgb, 16), n4 = min(tex2D(_MainTex, i.uv - float2(0, t.y)).rgb, 16);
                    float3 s0 = min(src.rgb, 16);
                    float3 mn = min(s0, min(min(n1, n2), min(n3, n4))), mx = max(s0, max(max(n1, n2), max(n3, n4)));
                    float3 amp = sqrt(saturate(min(mn, 2 - mx) / max(mx, 1e-3)));
                    float3 w = -amp * _Sharpen * 0.2;
                    float3 sh = max((s0 + (n1 + n2 + n3 + n4) * w) / (1 + 4 * w), 0);
                    if (!any(isnan(sh))) src.rgb = sh;
                }
                if (any(isnan(bl)) || any(isinf(bl))) bl = 0;
                float3 c = (min(src.rgb, 16) + bl * _Bloom) * (_Exposure / 0.6);
                const float3x3 inM = float3x3(0.59719, 0.35458, 0.04823,
                                              0.07600, 0.90834, 0.01566,
                                              0.02840, 0.13383, 0.83777);
                const float3x3 outM = float3x3(1.60475, -0.53108, -0.07367,
                                               -0.10208, 1.10813, -0.00605,
                                               -0.00327, -0.07276, 1.07602);
                c = mul(inM, c);
                c = RRTAndODTFit(c);
                c = mul(outM, c);
                c = saturate(c);
                if (_Grade > 0)
                {
                    // filmic grade: a touch more contrast and saturation, warm highlights, cool shadows, vignette
                    float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                    float3 g = lerp(l.xxx, c, 1.12);
                    g = saturate((g - 0.5) * 1.08 + 0.5);
                    g *= lerp(float3(0.96, 0.99, 1.05), float3(1.04, 1.0, 0.95), smoothstep(0.15, 0.8, l));
                    float2 q = i.uv - 0.5;
                    g *= 1 - _Vignette * dot(q, q) * 1.6;
                    c = lerp(c, g, _Grade);
                }
                return float4(saturate(c), src.a);
            }
            ENDCG
        }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragPre
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragUp
            ENDCG }
    }
}
