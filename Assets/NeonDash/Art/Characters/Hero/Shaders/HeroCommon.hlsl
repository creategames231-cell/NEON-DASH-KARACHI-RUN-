#ifndef ND_HERO_COMMON
#define ND_HERO_COMMON
// Shared by the hero's skin, hair and eye shaders: one sun with shadows, sky light, fog.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; half4 c : COLOR; };
struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 t : TEXCOORD3; half4 c : COLOR; half fog : TEXCOORD4; };

V HeroVert(A i)
{
    V o;
    VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
    VertexNormalInputs f = GetVertexNormalInputs(i.n, i.t);
    o.cs = p.positionCS; o.ws = p.positionWS; o.uv = i.uv; o.n = f.normalWS;
    o.t = half4(f.tangentWS, i.t.w * GetOddNegativeScale());
    o.c = i.c; o.fog = ComputeFogFactor(p.positionCS.z);
    return o;
}

Light HeroSun(float3 ws)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(ws));
    sun.shadowAttenuation = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(ws));
    return sun;
}

half GgxSpec(half nh, half lh, half rough)      // same approximation as URP/Lit, F0 left to the caller
{
    half a = max(rough * rough, 0.003), a2 = a * a;
    half d = nh * nh * (a2 - 1) + 1.00001;
    return a2 / (d * d * max(0.1h, lh * lh) * (a * 4 + 2));
}
#endif
