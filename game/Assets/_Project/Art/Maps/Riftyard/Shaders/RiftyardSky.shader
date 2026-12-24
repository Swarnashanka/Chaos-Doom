// Dusk skybox for the Riftyard arena (built-in pipeline).
// Deep indigo zenith -> blue-grey horizon, a warm amber sunset band and sun
// halo on the sun side, and a dark void below the horizon.  Colours are
// authored for the project's Gamma colour space.
Shader "ChaosDoom/Riftyard Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.03, 0.048, 0.105, 1)
        _Mid ("Mid Sky", Color) = (0.075, 0.115, 0.215, 1)
        _Horizon ("Horizon", Color) = (0.20, 0.235, 0.33, 1)
        _Glow ("Sunset Glow", Color) = (0.98, 0.46, 0.16, 1)
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.85
        _Ground ("Below Horizon", Color) = (0.028, 0.04, 0.062, 1)
        _SunDir ("Sun Direction", Vector) = (0.458, 0.669, -0.585, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.80, 0.55, 1)
        _SunSize ("Sun Size", Range(0.0001, 0.05)) = 0.0012
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Zenith;
            fixed4 _Mid;
            fixed4 _Horizon;
            fixed4 _Glow;
            fixed4 _Ground;
            fixed4 _SunColor;
            float4 _SunDir;
            float _GlowStrength;
            float _SunSize;

            struct appdata_sky
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_sky v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float up = saturate(d.y);

                // Vertical gradient: horizon -> mid sky -> zenith.
                float t1 = smoothstep(0.0, 0.30, up);
                float t2 = smoothstep(0.24, 0.90, up);
                fixed3 col = lerp(_Horizon.rgb, _Mid.rgb, t1);
                col = lerp(col, _Zenith.rgb, t2);

                // Warm sunset band hugging the horizon on the sun side.
                float2 dh = normalize(d.xz + float2(1e-5, 1e-5));
                float2 sh = normalize(sun.xz + float2(1e-5, 1e-5));
                float toward = saturate(dot(dh, sh) * 0.5 + 0.5);
                float band = exp(-up * 8.5);
                col += _Glow.rgb * pow(toward, 3.0) * band * _GlowStrength;
                col += _Glow.rgb * pow(toward, 1.5) * t1 * (1.0 - t1) * 0.35 * _GlowStrength;

                // Sun disc and halo, only above the horizon.
                float sd = saturate(dot(d, sun));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.55, sd);
                float halo = pow(sd, 220.0) * 0.85 + pow(sd, 22.0) * 0.22;
                col += _SunColor.rgb * (disc * 1.3 + halo) * smoothstep(-0.02, 0.02, d.y);

                // Fade to the dark void below the horizon.
                float below = smoothstep(0.0, -0.06, d.y);
                col = lerp(col, _Ground.rgb, below);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
