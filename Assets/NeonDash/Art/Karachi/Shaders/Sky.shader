// Karachi sky: blue thinning into dust at the horizon, a glow round the sun, clouds with real depth, and the far skyline rendered in Blender (sky_kit.py).
Shader "NeonDash/Sky"
{
    Properties
    {
        [NoScaleOffset] _City("Skyline (alpha: how much comes through the haze)", 2D) = "black" {}
        _Horizon("Horizon of a clear day", Color) = (0.85,0.80,0.72,1) _Middle("Lower sky", Color) = (0.66,0.80,0.89,1) _Top("Upper sky", Color) = (0.44,0.66,0.84,1)
        _Tint("Tint (linear)", Vector) = (1,1,1,1) _Grey("Overcast", Range(0,1)) = 0 _Clear("How far one can see", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fragment _ ND_FLAT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Air.hlsl"
            TEXTURE2D(_City); SAMPLER(sampler_City);
            CBUFFER_START(UnityPerMaterial) half4 _Horizon, _Middle, _Top; float4 _Tint; float _Grey, _Clear; CBUFFER_END
            float _NDCloudSteps;
            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }

            // How thick the cloud is at a place of its layer; up: 0 flat base, 1 top of the highest heaps.
            half Thick(float2 uv, half up, bool fine)
            {
                half4 n = SAMPLE_TEXTURE2D_LOD(_NDCloudTex, sampler_NDCloudTex, uv, 0); half big = n.r * 0.62 + n.b * 0.38;
                half d = big - (1 - _NDCloud.x) * 0.86 - 0.07 - up * up * 0.30 * (1 - 0.6 * _Grey) - (1 - smoothstep(0, 0.12, up)) * 0.05;
                if (fine) d -= (1 - SAMPLE_TEXTURE2D_LOD(_NDCloudTex, sampler_NDCloudTex, uv * 3.7 + _NDCloud.zw * 1.5, 0).g) * 0.13;
                return saturate(d * 6);
            }
            // Walks through the cloud layer. rgb: light from it, a: how much of the sky is covered.
            half4 Clouds(float3 d, float2 pixel, half3 sunlit, half3 shade)
            {
                float steps = clamp(_NDCloudSteps, 4, 12), jitter = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
                float2 toSun = _MainLightPosition.xz / max(_MainLightPosition.y, 0.3) * 0.030; half through = 1; half3 light = 0;
                half forward = 0.75 + 1.6 * SunHaze(d);
                [loop] for (int i = 0; i < 12; i++)
                {
                    if (i >= (int)steps || through < 0.03) break;
                    half up = (i + jitter) / steps; float2 uv = d.xz * (1 + 0.34 * up) / (d.y + 0.16) * 0.15 + _NDCloud.zw;
                    half here = Thick(uv, up, true); if (here < 0.01) continue;
                    half above = Thick(uv + toSun * 0.5, min(up + 0.25, 1), false) + Thick(uv + toSun, min(up + 0.5, 1), false);      // cloud between here and the sun
                    half hide = 1 - exp(-here * 7.5 / steps); half lit = exp(-above * 1.25) * (1 - 0.45 * exp(-here * 3));             // dark edges of powder
                    light += through * hide * (lerp(shade * 0.72, shade, up) + sunlit * lit * forward); through *= 1 - hide;
                }
                return half4(light, 1 - through);
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir); half e = asin(clamp(d.y, -1, 1)) * 57.29578; half open = 1 - _Grey;
                half3 c = lerp(_Horizon.rgb, lerp(_Middle.rgb, _Top.rgb, saturate((e - 22) / 50)), smoothstep(0, 1, saturate((e - 2) / 24)));
                c = lerp(c, dot(c, half3(0.2126, 0.7152, 0.0722)).xxx, _Grey) * _Tint.rgb;
                half sun = dot(d, _MainLightPosition.xyz); c += _NDGlow.rgb * SunHaze(d) + _MainLightColor.rgb * open * (smoothstep(0.99955, 0.9998, sun) * 6);
                if (d.y > 0.015)
                {
                    half white = dot(c, 0.3333);
                    half4 cloud = Clouds(d, i.cs.xy, _MainLightColor.rgb * lerp(0.50, 0.16, _Grey), lerp(half3(0.56, 0.62, 0.70), white * half3(0.72, 0.84, 0.97), _Grey));
                    // a closed sky still has folds: darker and lighter bellies of cloud
                    float2 fold = d.xz / (d.y + 0.16) * 0.15 + _NDCloud.zw; half belly = SAMPLE_TEXTURE2D_LOD(_NDCloudTex, sampler_NDCloudTex, fold * 1.3, 0).r * 0.7 + SAMPLE_TEXTURE2D_LOD(_NDCloudTex, sampler_NDCloudTex, fold * 3.1, 0).g * 0.3;
                    cloud.rgb *= 1 + _Grey * (belly - 0.5) * 0.85;
                    half near = smoothstep(0.03, 0.30, d.y); c = c * (1 - cloud.a * near) + cloud.rgb * near;       // the far ones sink into the haze
                }
                float2 at = float2(atan2(d.x, d.z) * INV_PI + 0.5, (e + 1.5) / 22.5);
                half4 city = SAMPLE_TEXTURE2D_LOD(_City, sampler_City, at, 0.5); half in01 = step(at.y, 0.995);
                half3 walls = city.rgb * (_MainLightColor.rgb * 0.26 + _Tint.rgb * 0.30) * lerp(half3(0.80, 0.93, 1.12), 1, _Grey);
                c = lerp(c, walls, saturate(city.a * 1.35) * in01 * _Clear * smoothstep(-1, 5, e));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
