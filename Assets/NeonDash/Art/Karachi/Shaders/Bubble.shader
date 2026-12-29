// Shield bubble: bright rim, clear middle.
Shader "NeonDash/Bubble"
{
    Properties { [MainColor] _BaseColor("Colour", Color) = (0.3,1,0.6,1) _Power("Rim", Float) = 2.6 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; half _Power;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target
            {
                half rim = pow(1 - saturate(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.ws))), _Power);
                half band = 0.75 + 0.25 * sin(i.ws.y * 14 - _Time.y * 6);
                return half4(_BaseColor.rgb, saturate(rim * band + 0.05) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
