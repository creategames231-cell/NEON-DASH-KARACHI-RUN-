// The air between the eye and the city, shared by the street, the sky and the smoke. Set by WeatherView and Atmosphere.
#ifndef ND_AIR
#define ND_AIR
TEXTURE2D(_NDCloudTex); SAMPLER(sampler_NDCloudTex);
half4 _NDGlow;      // rgb: light the haze throws back from the sun; a: how strongly the near haze turns blue
float4 _NDCloud;    // x: share of the sky in cloud, y: depth of the shadows on the street, zw: how far the clouds have drifted
float _NDTravel;    // metres of street that lie behind the world's origin

// More light reaches the eye when looking towards the sun (Henyey-Greenstein, g = 0.6), none extra when looking away from it.
half SunHaze(half3 dir) { half c = dot(dir, _MainLightPosition.xyz); return max(0, 0.16 * pow(max(1.36 - 1.2 * c, 0.02), -1.5) - 0.05); }
half3 AirColor(half3 dir) { return unity_FogColor.rgb + _NDGlow.rgb * SunHaze(dir); }
// Far things lose their blue first and take on the colour of the air; dust lies thickest near the ground.
half3 ThroughAir(half3 col, float3 ws, half fog)
{
    half clear = ComputeFogIntensity(fog); half3 dir = -GetWorldSpaceNormalizeViewDir(ws);
    half3 t = pow(saturate(clear), half3(0.86, 1.0, 1.0 + 0.45 * _NDGlow.a) * lerp(1.2, 0.85, saturate(ws.y / 16)));
    half3 air = AirColor(dir); air = lerp(air, air * half3(0.86, 0.97, 1.16), _NDGlow.a * clear);
    return col * t + air * (1 - t);
}
// Shadows of the clouds, wandering over the street. 1 = sun.
half CloudSun(float3 ws)
{
    half n = SAMPLE_TEXTURE2D(_NDCloudTex, sampler_NDCloudTex, (ws.xz + float2(0, _NDTravel)) / 260 + _NDCloud.zw * 6).b;
    return 1 - _NDCloud.y * smoothstep(0.98 - _NDCloud.x, 1.14 - _NDCloud.x, n);
}
#endif
