// Skin: light bleeds softly and redder past the shadow line, thin parts glow against the sun, two layers of shine (skin and its oil).
Shader "NeonDash/HeroSkin"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Pores and lines", 2D) = "bump" {}
        _BumpScale("Relief", Range(0,2)) = 1
        _MaskMap("Smoothness, occlusion, thinness", 2D) = "gray" {}
        _Scatter("Scatter colour", Color) = (0.85,0.28,0.16,1)
        _Wrap("Scatter width", Range(0,1)) = 0.32
        _Shine("Shine", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "HeroCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half4 _Scatter; half _BumpScale; half _Wrap; half _Shine;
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
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).rgb;
                half3 ts = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 ng = normalize(i.n), b = i.t.w * cross(i.n, i.t.xyz);
                half3 n = normalize(ts.x * i.t.xyz + ts.y * b + ts.z * i.n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun = HeroSun(i.ws);
                half3 l = sun.direction, h = normalize(l + v);
                half nl = dot(n, l), soft = dot(ng, l), shade = sun.shadowAttenuation;

                // each colour travels a different way under the skin: red furthest, and it ignores the fine relief most
                half3 w = _Wrap * _Scatter.rgb;
                half3 d = lerp(nl.xxx, soft.xxx, half3(0.65, 0.3, 0.2));
                half3 lit = saturate((d + w) / ((1 + w) * (1 + w)));
                half3 shadow = lerp(shade.xxx, sqrt(shade).xxx, _Scatter.rgb * 0.6);
                half3 diffuse = sun.color * lit * shadow;
                half back = pow(saturate(dot(v, -normalize(l + ng * 0.4))), 3) * mask.b;
                diffuse += sun.color * _Scatter.rgb * back * 0.6 * (0.3 + 0.7 * shade);

                half3 ao = pow(saturate(mask.g), half3(0.75, 1.05, 1.15));      // creases go warm, not grey
                half3 sky = SampleSH(normalize(lerp(n, ng, 0.4))) * ao;

                half nv = saturate(dot(n, v)), nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
                half3 dx = ddx(n), dy = ddy(n);                  // from afar one pixel spans many normals: widen the shine instead of sparkling
                half rough = sqrt(saturate((1 - mask.r) * (1 - mask.r) + min(0.5 * (dot(dx, dx) + dot(dy, dy)), 0.35)));
                half gloss = GgxSpec(nh, lh, rough) * 0.8 + GgxSpec(nh, lh, rough * 0.62) * 0.2;
                half3 spec = sun.color * (0.028 * _Shine * gloss * saturate(nl) * shade);
                spec = min(spec, 0.2);
                half fres = 0.028 + 0.30 * pow(1 - nv, 5) * mask.r;
                spec += SampleSH(reflect(-v, n)) * (fres * _Shine * mask.g);
                return half4(MixFog(albedo * (diffuse + sky) + spec, i.fog), 1);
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
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(n), _LightDirection)));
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
