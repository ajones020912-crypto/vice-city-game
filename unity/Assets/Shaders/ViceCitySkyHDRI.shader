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
            sampler2D _Tex; float _Exposure, _Yaw; float4 _SunDir, _SunCol, _Horizon;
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
                float3 col = e.rgb * e.a * 8;
                // below the horizon: haze toward a neutral ground colour (the city and sea cover it anyway)
                col = lerp(col, _Horizon.rgb, smoothstep(0.0, -0.08, d.y));
                float sd = dot(d, normalize(_SunDir.xyz));
                col += _SunCol.rgb * (smoothstep(0.99985, 0.99995, sd) * 60 + pow(saturate(sd), 600) * 3);
                return float4(col * _Exposure, 1);
            }
            ENDCG
        }
    }
}
