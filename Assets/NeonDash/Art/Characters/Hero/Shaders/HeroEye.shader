// Eye: the iris sits behind a clear, wet cornea, so it shifts with the view and catches a small sharp light.
Shader "NeonDash/HeroEye"
{
    Properties
    {
        [MainTexture] _BaseMap("Eye (polar, pupil in the middle)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Depth("Iris depth", Range(0,0.06)) = 0.022
        _Wet("Wetness", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "HeroCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Depth; half _Wet;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex HeroVert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.ws), b = i.t.w * cross(i.n, i.t.xyz);
                float r = length(i.uv - 0.5);
                half iris = smoothstep(0.124, 0.108, r);
                float2 side = float2(dot(v, normalize(i.t.xyz)), dot(v, normalize(b)));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv - side * _Depth * iris).rgb * _BaseColor.rgb;
                Light sun = HeroSun(i.ws);
                half shade = sun.shadowAttenuation;
                half3 lit = saturate((dot(n, sun.direction) + half3(0.45, 0.32, 0.28)) / 1.4) * sun.color * lerp(0.35, 1, shade) + SampleSH(n) * 0.85;
                half3 h = normalize(v + sun.direction);
                half3 col = albedo * lit;
                half fres = 0.03 + 0.5 * pow(1 - saturate(dot(n, v)), 5);
                half3 mirror = reflect(-v, n);
                col += SampleSH(mirror) * (fres * _Wet * (0.6 + iris)) * smoothstep(-0.2, 0.5, mirror.y);
                col += sun.color * (0.9 * _Wet * pow(saturate(dot(n, h)), 700) * shade);
                // the open sky above the viewer, as a small soft window: eyes without any glint look dead
                half3 window = normalize(v + half3(0, 0.17, 0) + 0.15 * cross(v, half3(0, 1, 0)));
                col += SampleSH(half3(0, 1, 0)) * (1.1 * _Wet * smoothstep(0.9962, 0.9985, dot(n, window)));
                return half4(MixFog(col, i.fog), 1);
            }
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
