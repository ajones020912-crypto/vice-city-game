// Port of the browser game's sky ShaderMaterial (gradient + sun glow + clouds + stars). Used as the skybox.
// Directions are converted to the browser game's axes (x flipped) so sun/cloud placement matches exactly.
Shader "ViceCity/Sky"
{
    Properties
    {
        _CloudTex ("Clouds", 2D) = "black" {}
        _Top ("Top (linear)", Vector) = (0.2, 0.48, 0.9, 0)
        _Hor ("Horizon (linear)", Vector) = (0.72, 0.86, 0.96, 0)
        _SunDir ("Sun dir (game axes)", Vector) = (0.77, 0.52, 0.37, 0)
        _Night ("Night", Float) = 0
        _Tw ("Twilight", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _CloudTex;
            float4 _Top, _Hor, _SunDir;
            float _Night, _Tw;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(float4 v : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v);
                o.dir = v.xyz;
                return o;
            }

            float h3(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir); d.x = -d.x;
                float3 top = _Top.xyz, hor = _Hor.xyz, sunDir = normalize(_SunDir.xyz);
                float y = d.y;
                float3 col = lerp(hor, top, pow(saturate(y), 0.55));
                if (y < 0.0) col = lerp(hor, hor * 0.7, saturate(-y * 4.0));
                float s = max(dot(d, sunDir), 0.0);
                col += float3(1.0, 0.85, 0.6) * (pow(s, 900.0) * 5.0 + pow(s, 24.0) * 0.35) * (1.0 - _Night);
                float az = max(dot(normalize(d.xz + 1e-4), normalize(sunDir.xz + 1e-4)), 0.0);
                col += float3(1.0, 0.45, 0.2) * _Tw * pow(az, 5.0) * pow(saturate(1.0 - abs(y) * 1.6), 3.0) * 0.9;
                float2 cloudUV = float2(atan2(d.z, d.x) / 6.2831853 + 0.5 + _Time.y * 0.0007, acos(clamp(d.y, -1.0, 1.0)) / 3.14159265);
                float cloudNoise = tex2Dlod(_CloudTex, float4(cloudUV, 0, 0)).r;
                float clouds = smoothstep(0.46, 0.66, cloudNoise) * smoothstep(0.0, 0.22, y);
                float3 cloudColor = lerp(float3(0.22, 0.27, 0.39), float3(0.95, 0.96, 0.98), 1.0 - _Night);
                col = lerp(col, cloudColor, clouds * 0.68);
                float ms = max(dot(d, -sunDir), 0.0);
                col += float3(0.75, 0.85, 1.0) * pow(ms, 1400.0) * 3.0 * _Night;
                float3 q = floor(d * 260.0);
                float st = step(0.9972, h3(q)) * smoothstep(0.02, 0.25, y) * _Night * (1.0 - clouds);
                col += st;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
