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
            sampler2D _Tex; float _Exposure, _Yaw, _Day, _Dusk, _Night; float _VCOvercast, _VCFlash, _VCGlowK, _VCCirrus, _VCStorm; float4 _VCDuskA, _VCDuskB, _VCCloudLit, _VCWind; float4 _SunDir, _SunCol, _Horizon, _MoonDir;
            float H3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            // value noise + fBm for the weather's own cloud layer (WEATHER_V2)
            float N2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H3(float3(i, 0)), H3(float3(i + float2(1, 0), 0)), f.x), lerp(H3(float3(i + float2(0, 1), 0)), H3(float3(i + 1, 0)), f.x), f.y); }
            float Fbm(float2 p) { float v = 0, a = .5; for (int k = 0; k < 5; k++) { v += a * N2(p); p = p * 2.03 + 17.1; a *= .5; } return v; }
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
                float3 duskA = _VCDuskA.a > 0 ? _VCDuskA.rgb : float3(1, .5, .22), duskB = _VCDuskB.a > 0 ? _VCDuskB.rgb : float3(.92, .45, .55);
                float3 cloudLit = _VCCloudLit.a > 0 ? _VCCloudLit.rgb : float3(1, .7, .45);
                float gk = _VCGlowK > 0 ? _VCGlowK : 1, dk = saturate(_Dusk * gk);
                float3 day = pano * lerp(float3(1, 1, 1), lerp(float3(1, 1, 1), duskA, .45), dk) * _Exposure;
                // sunrise / sunset: orange band on the horizon, strongest towards the sun, pink higher up
                float2 hz = normalize(d.xz + 1e-5), sz = normalize(sunD.xz + 1e-5);
                float side = dot(hz, sz) * 0.5 + 0.5;
                float band = pow(1 - up, 4) * smoothstep(-0.12, 0.02, d.y);
                // the day's sunset palette (Weather.cs): hot band by the sun, second colour higher up and around the sky
                float3 glow = (duskA * band * (0.25 + 1.2 * side * side) + duskB * pow(1 - up, 2) * 0.3) * _Dusk * 1.6 * gk;
                glow += lerp(float3(1.0, 0.6, 0.3), duskA, .6) * pow(saturate(sd), 12) * _Dusk * 1.2 * gk;
                // night: deep blue gradient, faint clouds, stars and the moon
                float3 nightCol = lerp(float3(0.012, 0.02, 0.045), float3(0.002, 0.004, 0.012), up);
                nightCol += dot(pano, float3(0.21, 0.72, 0.07)) * _Exposure * float3(0.012, 0.016, 0.03);
                float3 sp = d * 420;
                float st = step(0.9965, H3(floor(sp))) * smoothstep(0.02, 0.25, d.y);
                float tw = 0.6 + 0.4 * sin(_Time.y * 3 + H3(floor(sp) + 7) * 40);
                nightCol += st * tw * 0.9;
                float md = dot(d, normalize(_MoonDir.xyz));
                nightCol += float3(0.85, 0.9, 1.0) * (smoothstep(0.99955, 0.99975, md) * 3 + pow(saturate(md), 300) * 0.12);
                // weather clouds (WEATHER_V2): a moving fBm layer projected on a dome; cover thickens it into an overcast
                // deck with dark storm bases. With clear skies a thin high layer (the day's cirrus) catches the sunset.
                float2 cp = d.xz / (d.y + .12) * 1.6 + _VCWind.xz * _Time.y * .0016;
                float cn = Fbm(cp), cnD = Fbm(cp * 2.7 + 5.3);
                float cv = max(_VCOvercast, _VCCirrus * _Dusk), lo = lerp(.62, .2, cv);
                float cl = smoothstep(lo, lo + lerp(.12, .34, cv), cn * .8 + cnD * .2) * smoothstep(0.0, 0.12, d.y) * saturate(cv * 4);
                cl = max(cl, _VCOvercast * _VCOvercast * smoothstep(-0.04, 0.14, d.y) * .9);
                float thick = smoothstep(lo, lo + .4, cn);
                float3 deck = lerp(float3(0.62, 0.65, 0.7), float3(0.32, 0.35, 0.4), thick * _VCOvercast);
                deck = lerp(deck, float3(0.16, 0.18, 0.21), _VCStorm * (.45 + .55 * thick)) * _Exposure * 0.9;
                // sunset light on the undersides: lit toward the sun, shaded away from it
                deck = lerp(deck, duskB * .35 * _Exposure, saturate(dk * .6 * (1 - side)));
                deck = lerp(deck, cloudLit * _Exposure * 1.3, saturate(dk * (.3 + .7 * side * side) * (1 - thick * _VCOvercast * .85)));
                day = lerp(day, deck, cl * .92); glow *= 1 - _VCOvercast * 0.8;
                nightCol = lerp(nightCol, float3(0.014, 0.012, 0.011) + float3(0.01, 0.006, 0.003) * _VCOvercast, cl);
                float3 col = day * _Day + glow + nightCol * _Night * (1 - _Day);
                col += float3(0.7, 0.75, 0.9) * _VCFlash * (0.4 + 0.6 * up);
                // the sun disc (its colour already fades as it sets)
                col += (1 - _VCOvercast) * (1 - cl * .9) * _SunCol.rgb * (smoothstep(0.99985, 0.99995, sd) * 60 + pow(saturate(sd), 600) * 3) * _Exposure * smoothstep(-0.03, 0.02, sunD.y);
                // GOLDEN_HOUR_V1: a big evening sun with a warm halo, cut off by the horizon as it drops into the sea
                float golden = smoothstep(-0.07, -0.045, sunD.y) * (1 - smoothstep(0.15, 0.4, sunD.y)) * smoothstep(0.3, 0.7, -sunD.z) * (1 - _VCOvercast * 0.9);
                float3 sq = d - sunD; sq.y *= 1.15;
                float disc = smoothstep(0.04, 0.035, length(sq)) * smoothstep(-0.001, 0.002, d.y) * golden * (1 - cl * 0.6);
                float3 discC = lerp(duskA * float3(1, 0.8, 0.7), float3(1, 0.8, 0.45), smoothstep(0.0, 0.22, sunD.y));
                col += discC * pow(saturate(sd), 160) * golden * 0.6 * smoothstep(-0.02, 0.02, d.y);
                col = lerp(col, discC * 4.5, disc);
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
