// The painted Karachi sky. Unlike Unity's panoramic sky it can close with grey cloud and meet any colour of haze at the horizon.
Shader "NeonDash/Sky"
{
    Properties { _MainTex("Panorama", 2D) = "grey" {} _Tint("Tint (linear)", Vector) = (1,1,1,1) _Grey("Overcast", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; float4 _Tint; float _Grey; CBUFFER_END
            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir); float2 uv = float2(0.5, 1.0) - float2(atan2(d.z, d.x) * 0.5, acos(d.y)) * INV_PI;
                half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
                half g = dot(c, half3(0.2126, 0.7152, 0.0722));
                return half4(lerp(c, g.xxx, _Grey) * _Tint.rgb, 1);
            }
            ENDHLSL
        }
    }
}
