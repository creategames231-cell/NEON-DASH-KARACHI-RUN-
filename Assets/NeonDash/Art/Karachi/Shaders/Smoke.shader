// Smoke and dust: soft puffs (rendered as volumes in Blender) in the light of the street, fading before they fill the picture.
Shader "NeonDash/Smoke"
{
    Properties { [MainTexture] _BaseMap("Puffs", 2D) = "white" {} _Near("Gone at, whole at (metres from the eye)", Vector) = (1.5,5,0,0) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Air.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; float4 _Near; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half4 c : COLOR; half fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz); o.cs = p.positionCS; o.ws = p.positionWS; o.uv = i.uv; o.fog = ComputeFogFactor(p.positionCS.z); o.c = i.c;
                o.c.a *= smoothstep(_Near.x, _Near.y, p.positionCS.w); o.c.rgb *= _MainLightColor.rgb * 0.62 + SampleSH(half3(0, 1, 0)) * 0.95; return o;
            }
            half4 frag(V i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); return half4(ThroughAir(t.rgb * i.c.rgb, i.ws, i.fog), saturate(t.a * 1.5) * i.c.a); }
            ENDHLSL
        }
    }
}
