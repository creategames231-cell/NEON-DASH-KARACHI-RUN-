// Karachi street surface: texture x vertex colour (tint and baked occlusion), one sun with shadows, sky light, fog.
// _RELIEF adds bumps, gloss and large stains from one more texture; low graphics (ND_FLAT) leaves them out.
// Much cheaper than URP/Lit, which matters on phones: no additional lights, no metallic workflow, no lightmaps.
Shader "NeonDash/Street"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _TexGain("Texture gain", Float) = 1
        _TexAmount("Texture amount", Range(0,1)) = 1
        [NoScaleOffset] _DetailMap("Relief (RG normal, B gloss)", 2D) = "gray" {}
        _Bump("Bump", Float) = 1
        _Stains("1 / mean brightness of the texture, for the large stains", Float) = 1
        _Grime("Street dirt near the ground", Range(0,1)) = 0
        _Gloss("Gloss", Range(0,1)) = 0
        _Glow("Glow", Float) = 0
        _SkyTint("Reflected sky", Color) = (0.62,0.74,0.86,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_DetailMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half4 _SkyTint; half _TexGain; half _TexAmount; half _Gloss; half _Glow; half _Cull; half _Bump; half _Stains; half _Grime;
        CBUFFER_END
        #include "Air.hlsl"
        half _NDWet;     // set by WeatherView for the whole street: 0 dry, 1 raining
        half _NDHeat;    // the same for a very hot day
        // Rings of single drops in the puddles: one drop in each cell of a grid, again and again. Returns the slope of the water.
        half2 Rings(float2 p, float time)
        {
            float2 cell = floor(p), f = frac(p) - 0.5; float h = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
            float age = frac(time + h); f -= (float2(frac(h * 17.3), frac(h * 41.7)) - 0.5) * 0.4; float d = length(f) + 1e-4;
            return (half2)(f / d * sin((d - age * 0.55) * 42) * saturate(1 - abs(d - age * 0.55) * 9) * (1 - age));
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _RELIEF
            #pragma multi_compile_fragment _ ND_FLAT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // What a wet road mirrors, worked out instead of drawn twice: the two rows of shops with their lit fronts and coloured boards, and the sky between them.
            half3 Mirrored(float3 at, float3 r, half3 light, half3 sky)
            {
                float far = min((8.3 - at.x * sign(r.x)) / max(abs(r.x), 1e-3), 160); float y = at.y + max(r.y, 0.01) * far, z = frac((at.z + r.z * far) / 40) * 12;
                float h = frac(sin(floor(z) * 78.233 + (r.x > 0 ? 3.1 : 0)) * 437.585); half edge = smoothstep(0, 0.06, frac(z)) * smoothstep(1, 0.94, frac(z));
                half3 board = saturate(abs(frac(h + half3(0, 0.667, 0.333)) * 6 - 3) - 1); board = lerp(board, dot(board, 0.33), 0.3) * 0.55 + 0.03;
                half3 shop = half3(0.42, 0.33, 0.24) * (0.5 + 0.7 * edge), wall = half3(0.36, 0.33, 0.30) * (0.75 + 0.5 * h) * (0.8 + 0.2 * step(0.35, frac(y / 3.2)));
                half3 c = lerp(shop, board * (0.4 + 0.6 * edge), smoothstep(2.7, 2.95, y)); c = lerp(c, wall, smoothstep(4.0, 4.25, y)) * (light * 1.15 + 0.08);
                c = lerp(c, sky, smoothstep(11, 15, y)); return lerp(c, sky, saturate(far / 130));
            }

            struct A { float4 pos : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 c : COLOR; half fog : TEXCOORD3; half3 sky : TEXCOORD4; };

            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.cs = p.positionCS; o.ws = p.positionWS;
                // Hot air: what is far away trembles, most of all near the road.
                float far = saturate((p.positionCS.w - 28) / 70);
                o.cs.x += sin(p.positionWS.y * 3.1 + p.positionWS.z * 0.4 + _Time.y * 5.3) * _NDHeat * far * (0.0035 + 0.005 * saturate(1 - p.positionWS.y / 5)) * o.cs.w;
                o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.c = i.c; o.fog = ComputeFogFactor(p.positionCS.z);
                o.sky = SampleSH(o.n);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 t = lerp(half3(1,1,1), SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _TexGain, _TexAmount);
                half3 albedo = t * i.c.rgb * _BaseColor.rgb;
                half3 n = normalize(i.n), face = n;
                half dryGloss = _Gloss, bounce = 1;
                #if defined(_RELIEF) && !defined(ND_FLAT)
                half3 d = SAMPLE_TEXTURE2D(_DetailMap, sampler_BaseMap, i.uv).rgb;
                // The meshes carry no tangents: the texture's directions come from how its coordinates change across the screen.
                float3 px = ddx(i.ws), py = ddy(i.ws); float2 ux = ddx(i.uv), uy = ddy(i.uv);
                float3 a = cross(py, face), b = cross(face, px);
                float3 T = a * ux.x + b * uy.x, B = a * ux.y + b * uy.y;
                float k = sign(dot(px, a)) * rsqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
                half2 slope = (d.rg * 2 - 1) * _Bump;
                n = normalize(face + T * (k * slope.x) + B * (k * slope.y));
                bounce = 1 + 0.6 * dot(n - face, half3(0.35, 0.8, -0.45));      // bumps also show in the shade
                dryGloss = max(dryGloss, d.b * 0.3);
                // The same texture again, much larger: stains that hide the repeat.
                half big = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * 0.17 + 0.37).g * _Stains;
                albedo *= lerp(1, big, 0.45);
                #endif
                // Dust and splashes climb up from the street, with an uneven edge.
                half dirt = _Grime * saturate(1 - i.ws.y / (0.5 + 1.3 * t.g)) * saturate(1.5 - abs(face.y) * 1.5);
                albedo *= lerp(half3(1,1,1), half3(0.5, 0.42, 0.34), dirt);
                // Rain: what faces up turns dark and shiny, with puddles. The pattern repeats every 40 m, like the street, so it stays put when the world origin moves.
                half wet = _NDWet * saturate(face.y * 4 - 3);
                float2 q = i.ws.xz * 0.15707963;
                half pool = saturate((sin(q.x * 6 + 2 * sin(q.y * 3)) * sin(q.y * 5 + 1.7 * sin(q.x * 9)) + 0.35 * sin(q.x * 23 + q.y * 14)) * 2.2 - 0.5);
                albedo *= 1 - wet * (0.38 + 0.2 * pool);
                n = normalize(lerp(n, face, wet * pool));
                #if !defined(ND_FLAT)
                if (wet * pool > 0.05) { half2 r = Rings(i.ws.xz * 2.5, _Time.y * 1.3) + Rings(i.ws.xz * 3.5 + 7.7, _Time.y * 1.7); n = normalize(n + half3(r.x, 0, r.y) * (0.16 * wet * pool)); }
                #endif
                half gloss = max(dryGloss, wet * (0.42 + 0.55 * pool));
                half3 skyTint = lerp(_SkyTint.rgb, unity_FogColor.rgb, _NDWet);
                Light sun = GetMainLight();
                half shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws));
                shade = lerp(shade, 1, GetMainLightShadowFade(i.ws));
                #if !defined(ND_FLAT)
                shade *= CloudSun(i.ws);
                #endif
                half lit = saturate(dot(n, sun.direction)) * shade;
                half3 col = albedo * (sun.color * lit + i.sky * bounce);
                // Clean paint, chrome and glass: a sun highlight and a cheap sky reflection.
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws), h = normalize(v + sun.direction);
                half f = gloss * (0.06 + 0.94 * pow(1 - saturate(dot(n, v)), 4));
                half up = saturate(reflect(-v, n).y * 0.8 + 0.35);
                col = lerp(col, skyTint * (0.35 + 0.9 * up), f * 0.75) + sun.color * (gloss * pow(saturate(dot(n, h)), 60) * shade);
                #if !defined(ND_FLAT)
                if (wet > 0.05 && i.ws.y < 0.4)
                {
                    half seen = pow(1 - saturate(v.y), 2.5), much = wet * lerp(0.16, 0.95, pool) * (0.12 + 0.88 * seen);
                    col = lerp(col, Mirrored(i.ws, reflect(-v, normalize(lerp(face, n, 0.5))), i.sky, skyTint), saturate(much));
                }
                #endif
                col += albedo * _Glow;
                // Mirage: on a hot day the road far ahead looks like water.
                half low = _NDHeat * saturate(face.y * 4 - 3) * smoothstep(0.085, 0.03, v.y);
                float2 m = float2(i.ws.x * 0.8, i.ws.z * 0.15707963);
                col = lerp(col, unity_FogColor.rgb * 1.12, low * smoothstep(0.1, 0.75, sin(m.y * 2 + sin(m.x + _Time.y * 0.9) + _Time.y * 0.35) * 0.5 + 0.5 + 0.2 * sin(m.x * 5 + _Time.y * 6 + m.y * 11)) * 0.85);
                return half4(ThroughAir(col, i.ws, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 pos : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float4 cs = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(n), _LightDirection));
                return ApplyShadowClamping(cs);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
