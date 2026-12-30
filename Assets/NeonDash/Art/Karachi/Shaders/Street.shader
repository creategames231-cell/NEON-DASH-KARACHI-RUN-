// Karachi street surface: texture x vertex colour (tint and baked occlusion), one sun with shadows, sky light, fog.
// Much cheaper than URP/Lit, which matters on phones: no additional lights, no metallic workflow, no lightmaps.
Shader "NeonDash/Street"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _TexGain("Texture gain", Float) = 1
        _TexAmount("Texture amount", Range(0,1)) = 1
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
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half4 _SkyTint; half _TexGain; half _TexAmount; half _Gloss; half _Glow; half _Cull;
        CBUFFER_END
        half _NDWet;     // set by WeatherView for the whole street: 0 dry, 1 raining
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 c : COLOR; half fog : TEXCOORD3; half3 sky : TEXCOORD4; };

            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.cs = p.positionCS; o.ws = p.positionWS;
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
                half3 n = normalize(i.n);
                // Rain: what faces up turns dark and shiny, with puddles. The pattern repeats every 40 m, like the street, so it stays put when the world origin moves.
                half wet = _NDWet * saturate(n.y * 4 - 3);
                float2 q = i.ws.xz * 0.15707963;
                half pool = saturate((sin(q.x * 6 + 2 * sin(q.y * 3)) * sin(q.y * 5 + 1.7 * sin(q.x * 9)) + 0.35 * sin(q.x * 23 + q.y * 14)) * 2.2 - 0.5);
                albedo *= 1 - wet * (0.38 + 0.2 * pool);
                half gloss = max(_Gloss, wet * (0.42 + 0.55 * pool));
                half3 skyTint = lerp(_SkyTint.rgb, unity_FogColor.rgb, _NDWet);
                Light sun = GetMainLight();
                half shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws));
                shade = lerp(shade, 1, GetMainLightShadowFade(i.ws));
                half lit = saturate(dot(n, sun.direction)) * shade;
                half3 col = albedo * (sun.color * lit + i.sky);
                // Clean paint, chrome and glass: a sun highlight and a cheap sky reflection.
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws), h = normalize(v + sun.direction);
                half f = gloss * (0.06 + 0.94 * pow(1 - saturate(dot(n, v)), 4));
                half up = saturate(reflect(-v, n).y * 0.8 + 0.35);
                col = lerp(col, skyTint * (0.35 + 0.9 * up), f * 0.75) + sun.color * (gloss * pow(saturate(dot(n, h)), 60) * shade);
                col += albedo * _Glow;
                return half4(MixFog(col, i.fog), 1);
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
