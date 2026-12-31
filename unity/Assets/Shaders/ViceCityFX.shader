// Particles and solid tracer quads with per-vertex colour and alpha, matching the browser's PARTICLES_V2 material.
// uv.x < 0 marks a solid quad. uv1 = (look, seed, age): 0 puff, 1 spark, 2 fire, 3 drop, 4 chip.
// Premultiplied blending, so sparks and fire can glow (alpha near 0) in the same draw call as smoke.
Shader "ViceCity/FX"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 look : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) float3 look : TEXCOORD2; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; o.look = v.look; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 col = i.color.rgb * _Color.rgb;
                float a = i.color.a * _Color.a, cover = 1;
                float kind = floor(i.look.x + .5), seed = i.look.y, age = i.look.z;
                float2 p = i.uv - .5;
                if (i.uv.x < 0) { }
                else if (kind == 1)
                {
                    float d = abs(p.y) * 2, head = saturate(p.x + .5);
                    a *= smoothstep(1, .1, d) * smoothstep(.5, .35, abs(p.x)) * (.25 + .75 * head);
                    col = (col + float3(1, .9, .7) * smoothstep(.6, 0, d) * (1 - age)) * 1.8; cover = .15;
                }
                else if (kind == 3) { float d = length(p) * 2; a *= smoothstep(1, .45, d); col += smoothstep(.55, 0, d) * .15; }
                else if (kind == 4) { a *= step(max(abs(p.x), abs(p.y)), .34); col *= .75 + .5 * step(0, p.y); }
                else
                {
                    float fire = kind == 2 ? 1 : 0;
                    float2 q = p * (fire > 0 ? 6 : 4) + float2(seed * 37, seed * 17 - age * (fire > 0 ? 5 : 1.2));
                    float n = vnoise(q) * .65 + vnoise(q * 2.3) * .35;
                    float d = length(p) * 2 + (n - .5) * (fire > 0 ? 1.5 : 1.1 + age * .6);
                    a *= smoothstep(1, fire > 0 ? .15 : .25, d) * smoothstep(.5, .38, length(p));
                    if (fire > 0) { col = lerp(col, float3(1, .95, .7), smoothstep(.7, 0, d) * (1 - age)) * (1.15 + n * .5); cover = .25 + .5 * age; }
                    else { col *= .82 + .36 * n + p.y * .4; a = saturate(a * (.75 + .5 * n)); }
                }
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c.rgb * a, a * cover);
            }
            ENDCG
        }
    }
}
