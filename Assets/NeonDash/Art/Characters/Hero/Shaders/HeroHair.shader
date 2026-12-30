// Hair cards: two highlights that run along the strands, dark roots, a solid core plus a soft blended fringe so strands stay thin.
Shader "NeonDash/HeroHair"
{
    Properties
    {
        [MainTexture] _BaseMap("Strands (rgb shade, a coverage)", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (0.05,0.037,0.03,1)
        _Tint("Second highlight", Color) = (0.42,0.27,0.18,1)
        _Shine("Shine", Range(0,2)) = 1
        _Cutoff("Solid from", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+20" }
        Cull Off
        HLSLINCLUDE
        #include "HeroCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half4 _Tint; half _Shine; half _Cutoff;
        CBUFFER_END
        half Strand(half3 t, half3 h, half power) { half th = dot(t, h); return smoothstep(-1, 0, th) * pow(saturate(1 - th * th), power * 0.5); }
        half3 HairColour(V i, half4 s)
        {
            half3 n = normalize(i.n), t = normalize(i.t.w * cross(i.n, i.t.xyz)), v = GetWorldSpaceNormalizeViewDir(i.ws);
            Light sun = HeroSun(i.ws);
            half3 l = sun.direction, h = normalize(l + v);
            half shade = sun.shadowAttenuation, jitter = s.r - 0.6, root = i.c.r;
            half nl = saturate(dot(n, l) * 0.75 + 0.25);
            half3 albedo = _BaseColor.rgb * (0.45 + 0.9 * s.r);
            half3 col = albedo * (sun.color * nl * shade + SampleSH(n)) * root;
            half facing = saturate(dot(n, l) * 2 + 0.4) * shade * root;
            col += sun.color * facing * _Shine * (0.045 * Strand(normalize(t + n * (jitter * 0.35 - 0.10)), h, 110) + _Tint.rgb * 0.11 * s.r * Strand(normalize(t + n * (jitter * 0.35 + 0.12)), h, 22));
            col += SampleSH(reflect(-v, n)) * 0.030 * _Shine * root * (0.4 + s.r);
            // sun through the outer strands
            col += sun.color * _Tint.rgb * (0.10 * pow(saturate(dot(v, -l)), 4) * i.c.g * shade);
            return MixFog(col, i.fog);
        }
        // mip maps wash thin strands out: push the coverage back up with distance
        // vertex colour: r root darkening, g along the strand, b 0 where the root should fade in (hairline, brows)
        half Cover(float2 uv, half a, half4 c) { a *= lerp(smoothstep(0, 0.35, c.g), 1, c.b); float2 d = float2(length(ddx(uv)), length(ddy(uv))) * 1024; return saturate(a * (1 + max(0, 0.5 * log2(max(max(d.x, d.y), 1e-4))) * 0.35)); }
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
                half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(Cover(i.uv, s.a, i.c) - _Cutoff);
                return half4(HairColour(i, s), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Fringe" Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex HeroVert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            half4 frag(V i) : SV_Target
            {
                half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = Cover(i.uv, s.a, i.c); clip(a - 0.03);
                return half4(HairColour(i, s), a);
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
            struct S { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            S vert(float4 pos : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                S o; o.uv = uv;
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(n), _LightDirection)));
                return o;
            }
            half4 frag(S i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.3); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct S { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            S vert(float4 pos : POSITION, float2 uv : TEXCOORD0, half4 c : COLOR) { S o; o.uv = uv; o.c = c; o.cs = TransformObjectToHClip(pos.xyz); return o; }
            half4 frag(S i) : SV_Target { clip(Cover(i.uv, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, i.c) - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
