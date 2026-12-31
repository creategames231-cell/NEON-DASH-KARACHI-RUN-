// The mark on the lane in which something is about to happen: stripes that run towards the runner.
Shader "NeonDash/Warn"
{
    Properties { _Color("Colour", Color) = (1,0.75,0.1,0.6) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                half s = frac(i.uv.y * 4 - abs(i.uv.x - 0.5) * 1.1 + _Time.y * 1.6), a = smoothstep(0.5, 0.54, s) * smoothstep(1, 0.96, s);
                half2 e = saturate((0.5 - abs(i.uv - 0.5)) * half2(9, 5)); return half4(_Color.rgb, _Color.a * a * e.x * e.y);
            }
            ENDHLSL
        }
    }
}
