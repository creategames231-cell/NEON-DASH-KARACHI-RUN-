// Lamps that flash by themselves: police red and blue in turn, orange blinkers. The vertex colour says which. Added to the picture, and seen through haze.
Shader "NeonDash/Beacon"
{
    Properties
    {
        [MainTexture] _BaseMap("Glow", 2D) = "white" {}
        _Speed("Flashes per second", Float) = 2.2
        _Power("Strength", Float) = 1.6
        _Haze("Swallowed by haze", Range(0,1)) = 0.35
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull [_Cull] Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half _Speed; half _Power; half _Haze; half _Cull; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 c : COLOR; };
            V vert(A i)
            {
                V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv;
                // blue answers red; each side gives two short flashes
                half t = frac(_Time.y * _Speed * 0.5 + (i.c.b > i.c.r ? 0.5 : 0)), on = smoothstep(0, 0.02, t) * (1 - smoothstep(0.13, 0.17, t)) + smoothstep(0.22, 0.24, t) * (1 - smoothstep(0.36, 0.42, t));
                half haze = lerp(1, saturate(ComputeFogIntensity(ComputeFogFactor(o.cs.z))), _Haze);
                o.c = i.c.rgb * (0.06 + on) * _Power * haze * i.c.a; return o;
            }
            half4 frag(V i) : SV_Target { half g = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a; return half4(i.c * g + g * g * g * dot(i.c, 0.33) * 0.6, 1); }
            ENDHLSL
        }
    }
}
