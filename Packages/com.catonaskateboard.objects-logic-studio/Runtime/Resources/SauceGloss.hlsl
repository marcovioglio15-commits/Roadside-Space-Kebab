#ifndef CATONASKATEBOARD_SAUCE_GLOSS_INCLUDED
#define CATONASKATEBOARD_SAUCE_GLOSS_INCLUDED

// Adds a view-dependent wet highlight without shifting hue or dimming the base colour.
// Normal and position are world-space. Gloss controls highlight strength and sharpness.
half3 ApplySauceGloss(half3 color, float3 normal, float3 position, half gloss)
{
    // Scale all channels together and keep the highlight within the available brightness range.
    half headroom = saturate(1.0 - max(color.r, max(color.g, color.b)));
    half facing = saturate(dot(normalize(normal), GetWorldSpaceNormalizeViewDir(position)));
    half highlight = pow(facing, lerp(12.0, 120.0, gloss)) * gloss;
    return color * (1.0 + headroom * highlight * 0.35);
}

#endif
