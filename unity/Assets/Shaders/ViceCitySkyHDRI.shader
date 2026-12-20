// Photographic sky: an equirectangular HDR panorama (Poly Haven "Kloofendal 48d Partly Cloudy (Pure Sky)", CC0)
// stored as RGBM (rgb * a * 8, linear), rotated so its sun lines up with the game's sun light.
// The bright sun disc is drawn analytically on top so it matches the directional light exactly.
Shader "ViceCity/SkyHDRI"
{
    Properties
    {
        _Tex ("RGBM panorama", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 1
        _Yaw ("Yaw (radians)", Float) = 0
        _SunDir ("Direction to the sun", Vector) = (0,1,0,0)
        _SunCol ("Sun disc colour", Color) = (1,0.95,0.85,1)
        _Horizon ("Below-horizon colour", Color) = (0.42,0.45,0.48,1)
        _MoonDir ("Direction to the moon", Vector) = (0,1,0,0)
        _Day ("Daylight 0-1", Float) = 1
        _Dusk ("Sunrise / sunset glow 0-1", Float) = 0
        _Night ("Night 0-1", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Tex; float _Exposure, _Yaw, _Day, _Dusk, _Night; float _VCOvercast, _VCFlash; float4 _SunDir, _SunCol, _Horizon, _MoonDir;
            float H3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float s = sin(_Yaw), c = cos(_Yaw);
                float3 r = float3(c * d.x - s * d.z, d.y, s * d.x + c * d.z);
                // Unity's x points the opposite way from the panorama's convention (glTF x flip)
                float u = atan2(-r.x, r.z) / (2 * UNITY_PI) + 0.5;
                float v = asin(clamp(r.y, -1, 1)) / UNITY_PI + 0.5;
                float4 e = tex2Dlod(_Tex, float4(u, v, 0, 0));
                float3 pano = e.rgb * e.a * 8;
                // below the horizon: haze toward a neutral ground colour (the city and sea cover it anyway)
                pano = lerp(pano, _Horizon.rgb, smoothstep(0.0, -0.08, d.y));
                float3 sunD = normalize(_SunDir.xyz);
                float sd = dot(d, sunD);
                float up = saturate(d.y);
                // day: the photographed sky, warmed and darkened towards sunrise / sunset
                float3 day = pano * lerp(float3(1, 1, 1), float3(1.0, 0.72, 0.62), _Dusk) * _Exposure;
                // sunrise / sunset: orange band on the horizon, strongest towards the sun, pink higher up
                float2 hz = normalize(d.xz + 1e-5), sz = normalize(sunD.xz + 1e-5);
                float side = dot(hz, sz) * 0.5 + 0.5;
                float band = pow(1 - up, 4) * smoothstep(-0.12, 0.02, d.y);
                float3 glow = (float3(1.0, 0.42, 0.16) * band * (0.25 + 1.2 * side * side) + float3(0.75, 0.32, 0.55) * pow(1 - up, 2) * 0.22) * _Dusk * 1.6;
                glow += float3(1.0, 0.6, 0.3) * pow(saturate(sd), 12) * _Dusk * 1.2;
                // night: deep blue gradient, faint clouds, stars and the moon
                float3 nightCol = lerp(float3(0.012, 0.02, 0.045), float3(0.002, 0.004, 0.012), up);
                nightCol += dot(pano, float3(0.21, 0.72, 0.07)) * _Exposure * float3(0.012, 0.016, 0.03);
                float3 sp = d * 420;
                float st = step(0.9965, H3(floor(sp))) * smoothstep(0.02, 0.25, d.y);
                float tw = 0.6 + 0.4 * sin(_Time.y * 3 + H3(floor(sp) + 7) * 40);
                nightCol += st * tw * 0.9;
                float md = dot(d, normalize(_MoonDir.xyz));
                nightCol += float3(0.85, 0.9, 1.0) * (smoothstep(0.99955, 0.99975, md) * 3 + pow(saturate(md), 300) * 0.12);
                // weather (global from Weather.cs): a flat grey cloud deck hides the panorama, stars and moon; lightning flashes it
                float3 deck = lerp(float3(0.30, 0.33, 0.37), float3(0.16, 0.18, 0.21), up) * _Exposure * 0.55;
                day = lerp(day, deck, _VCOvercast); glow *= 1 - _VCOvercast * 0.8; nightCol = lerp(nightCol, float3(0.008, 0.01, 0.014), _VCOvercast);
                float3 col = day * _Day + glow + nightCol * _Night * (1 - _Day);
                col += float3(0.7, 0.75, 0.9) * _VCFlash * (0.4 + 0.6 * up);
                // the sun disc (its colour already fades as it sets)
                col += (1 - _VCOvercast) * _SunCol.rgb * (smoothstep(0.99985, 0.99995, sd) * 60 + pow(saturate(sd), 600) * 3) * _Exposure * smoothstep(-0.03, 0.02, sunD.y);
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
