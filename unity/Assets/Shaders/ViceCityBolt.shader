// Lightning bolts (Weather.cs): unlit additive ribbons, no fog (strikes are far away, past the fog distance).
Shader "ViceCity/Bolt"
{
    Properties { _Color ("Color (HDR, alpha = fade)", Color) = (3, 3.1, 3.6, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            float4 frag (v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
