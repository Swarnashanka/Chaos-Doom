// Storm skybox for the advanced Riftyard arena (built-in pipeline).
// Deep navy zenith -> blue-grey storm horizon, a pale cold break near the sun,
// layered procedural cloud cover and a glowing cyan rift vortex overhead to the
// north.  Colours are authored for the project's Gamma colour space.
Shader "ChaosDoom/Riftyard Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.022, 0.035, 0.070, 1)
        _Mid ("Mid Sky", Color) = (0.065, 0.095, 0.155, 1)
        _Horizon ("Horizon", Color) = (0.145, 0.185, 0.245, 1)
        _Glow ("Sunset Glow", Color) = (0.22, 0.62, 0.78, 1)
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.52
        _Ground ("Below Horizon", Color) = (0.024, 0.036, 0.055, 1)
        _SunDir ("Sun Direction", Vector) = (0.458, 0.669, -0.585, 0)
        _SunColor ("Sun Color", Color) = (0.95, 0.82, 0.68, 1)
        _SunSize ("Sun Size", Range(0.0001, 0.05)) = 0.0010
        _CloudColor ("Cloud Color", Color) = (0.105, 0.135, 0.185, 1)
        _CloudStrength ("Cloud Strength", Range(0, 1.5)) = 0.68
        _VortexDir ("Vortex Direction", Vector) = (0.30, 0.46, 0.84, 0)
        _VortexColor ("Vortex Color", Color) = (0.24, 0.84, 1.0, 1)
        _VortexSize ("Vortex Size", Range(0.02, 1.5)) = 0.36
        _VortexStrength ("Vortex Strength", Range(0, 4)) = 1.45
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
            fixed4 _CloudColor;
            fixed4 _VortexColor;
            float4 _SunDir;
            float4 _VortexDir;
            float _GlowStrength;
            float _SunSize;
            float _CloudStrength;
            float _VortexSize;
            float _VortexStrength;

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

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float value_noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
                for (int i = 0; i < 4; i++)
                {
                    sum += value_noise(p) * amp;
                    p = mul(rot, p) * 2.03 + float2(17.3, -9.7);
                    amp *= 0.5;
                }
                return sum;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float3 vortex = normalize(_VortexDir.xyz);
                float up = saturate(d.y);

                // Vertical gradient: horizon -> mid sky -> zenith.
                float t1 = smoothstep(0.0, 0.30, up);
                float t2 = smoothstep(0.24, 0.90, up);
                fixed3 col = lerp(_Horizon.rgb, _Mid.rgb, t1);
                col = lerp(col, _Zenith.rgb, t2);

                // Cold horizon break on the sun side, mostly swallowed by storm.
                float2 dh = normalize(d.xz + float2(1e-5, 1e-5));
                float2 sh = normalize(sun.xz + float2(1e-5, 1e-5));
                float toward = saturate(dot(dh, sh) * 0.5 + 0.5);
                float band = exp(-up * 7.5);
                col += _Glow.rgb * pow(toward, 3.0) * band * _GlowStrength;
                col += _Glow.rgb * pow(toward, 1.5) * t1 * (1.0 - t1) * 0.30 * _GlowStrength;

                // Pale sun behind the overcast: disc and halo, above the horizon.
                float sd = saturate(dot(d, sun));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.55, sd);
                float halo = pow(sd, 200.0) * 0.55 + pow(sd, 18.0) * 0.18;
                col += _SunColor.rgb * (disc * 0.9 + halo) * smoothstep(-0.02, 0.02, d.y);

                // Layered storm cloud deck projected above the horizon.
                float cloudMask = 0.0;
                float cloudLight = 0.0;
                if (d.y > 0.005)
                {
                    float2 cp = d.xz / (d.y + 0.30) * 1.55;
                    float n = fbm(cp + float2(4.1, 2.3));
                    float n2 = fbm(cp * 2.3 + float2(-7.2, 5.6));
                    float cover = saturate((n * 0.72 + n2 * 0.28 - 0.34) * 2.1);
                    cloudMask = cover * smoothstep(0.0, 0.14, d.y);
                    // Slightly lighter rims toward the sun side.
                    cloudLight = pow(toward, 4.0) * (1.0 - cover) * 0.25;
                }

                // Cyan rift vortex: spiral bands around _VortexDir.
                float chord = length(d - vortex);
                float vortexMask = saturate(1.0 - chord / max(_VortexSize * 1.9, 0.02));
                float theta = acos(clamp(dot(d, vortex), -1.0, 1.0));
                float3 upRef = abs(vortex.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 tx = normalize(cross(upRef, vortex));
                float3 ty = cross(vortex, tx);
                float ang = atan2(dot(d, ty), dot(d, tx));
                float spiral = sin(ang * 3.0 + theta * 16.0 + fbm(float2(ang * 1.3, theta * 5.0)) * 3.0);
                float arms = saturate(spiral * 0.5 + 0.5);
                float eye = saturate(1.0 - theta / max(_VortexSize * 0.35, 0.02));
                float ring = saturate(1.0 - abs(theta - _VortexSize * 0.5) / max(_VortexSize * 0.5, 0.02));
                float vortexGlow = vortexMask * vortexMask * (0.35 + 0.65 * arms);
                vortexGlow += ring * ring * 0.55;
                vortexGlow += eye * eye * 0.9;
                vortexGlow *= saturate(1.15 - theta / max(_VortexSize * 1.9, 0.02)) * _VortexStrength;

                // Composite clouds: dark body, faint rim, lit from the vortex.
                fixed3 cloudBody = _CloudColor.rgb * (0.65 + 0.55 * cloudLight) + _Glow.rgb * cloudLight * 0.35;
                cloudBody += _VortexColor.rgb * vortexMask * 0.45;
                col = lerp(col, cloudBody, saturate(cloudMask * _CloudStrength));

                // Add the vortex on top, strongest through gaps but visible in cloud.
                col += _VortexColor.rgb * vortexGlow * (0.55 + 0.45 * (1.0 - cloudMask * 0.7));
                col += _VortexColor.rgb * pow(saturate(dot(d, vortex)), 26.0) * 0.18 * _VortexStrength;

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
