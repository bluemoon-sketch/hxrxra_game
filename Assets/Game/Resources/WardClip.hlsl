#ifndef WARD_CLIP_INCLUDED
#define WARD_CLIP_INCLUDED
float4 _WardOrigin;
float _WardFade;
float4 _WardPlanes[12], _WardExtents[12];

void WardClip(float3 world) {
    if (_WardFade > 0) {
        float3 cell = floor(world * 95.0);
        float noise = frac(dot(cell, float3(.1031, .11369, .13787)));
        clip(frac(noise * (noise + 31.32)) - _WardFade);
    }
    [loop] for (int n = 0; n < (int)_WardOrigin.w; ++n) {
        float4 plane = _WardPlanes[n];
        float end = dot(world.xz, plane.xy) - plane.z;
        if (end >= 0) continue;
        float start = dot(_WardOrigin.xz, plane.xy) - plane.z;
        float3 hit = lerp(_WardOrigin.xyz, world, start / max(start - end, .00001));
        float4 panel = _WardExtents[n];
        float along = dot(hit.xz - panel.xy, float2(-plane.y, plane.x));
        if (abs(along) < plane.w && hit.y >= panel.z && hit.y <= panel.w) discard;
    }
}
#endif
