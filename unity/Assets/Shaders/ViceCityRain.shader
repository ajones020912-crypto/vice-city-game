// Rain streaks (Weather.cs): a fixed set of thin quads in a box around the camera. The vertex shader drops them
// with time and wraps them inside the box, so the mesh never changes; streaks lean with the wind.
Shader "ViceCity/Rain"
{
    Properties { _Color ("Tint", Color) = (0.75, 0.8, 0.9, 0.35) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _VCRain; float4 _VCRainBox; float4 _VCWind; float _VCNight, _VCFlash;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                float3 box = _VCRainBox.xyz; float speed = 13 + v.seed.w * 6;
                float3 c = v.seed.xyz * box;                                  // streak centre inside the box
                c.y = fmod(c.y - _Time.y * speed + box.y * 100, box.y);
                c.xz = c.xz - box.xz * 0.5; c.y -= box.y * 0.35;
                float3 cam = _WorldSpaceCameraPos;
                float3 wp = cam + c;
                wp.xz += _VCWind.xz * (c.y + box.y * 0.35) * 0.04;
                // a camera-facing thin quad stretched along the fall direction
                float3 fall = normalize(float3(_VCWind.x * 0.06, -1, _VCWind.z * 0.06));
                float3 side = normalize(cross(fall, normalize(cam - wp)));
                float len = 0.55 + v.seed.w * 0.35, wid = 0.012;
                wp += fall * (v.uv.y - 0.5) * len + side * (v.uv.x - 0.5) * wid * 2;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                float n = step(v.seed.w, _VCRain);                             // show a share of the streaks by intensity
                float d = length(c);
                o.a = n * saturate(1 - d / (box.x * 0.55)) * saturate(d * 0.8);
                o.uv = v.uv;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float edge = 1 - abs(i.uv.x - 0.5) * 2;
                float tail = smoothstep(0, 0.4, i.uv.y) * smoothstep(1, 0.75, i.uv.y);
                fixed4 c = _Color;
                c.rgb *= lerp(1, 0.35, _VCNight); c.rgb += _VCFlash * 0.6;
                c.a *= edge * tail * i.a;
                return c;
            }
            ENDCG
        }
    }
}
