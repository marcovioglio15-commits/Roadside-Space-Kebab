#ifndef OBJECTS_LOGIC_SAUCE_CLOTH_INCLUDED
#define OBJECTS_LOGIC_SAUCE_CLOTH_INCLUDED

// The receiving material retains its existing alpha mask and lighting.
float _SauceClothCount;
float4 _SauceClothCenters[64];
float4 _SauceClothMetrics[64];
float4 _SauceClothColors[64];

void ApplySauceCloth_float(float3 Base, float2 UV, out float3 Color)
{
    Color = Base;
    for (int index = 0; index < (int)_SauceClothCount; index++)
    {
        float4 patch = _SauceClothCenters[index];
        float4 metric = _SauceClothMetrics[index];
        if (metric.w < 0.5 && patch.z <= _Time.y)
            continue;
        float2 delta = UV - patch.xy;
        float distance = dot(metric.xyz, float3(delta.x * delta.x, delta.x * delta.y, delta.y * delta.y));
        if (distance >= 0.95)
            continue;
        float angle = atan2(delta.y, delta.x);
        float edge = 0.85 + 0.10 * sin(angle * 5.0 + index);
        float coverage = 1.0 - smoothstep(edge - 0.2, edge, distance);
        float fade = metric.w > 0.5 ? 1.0 : smoothstep(0.0, max(0.001, patch.w), patch.z - _Time.y);
        float4 tint = _SauceClothColors[index];
        Color = lerp(Color, tint.rgb, coverage * fade * tint.a);
    }
}

void ApplySauceCloth_half(half3 Base, half2 UV, out half3 Color)
{
    float3 result;
    ApplySauceCloth_float(Base, UV, result);
    Color = result;
}

#endif
