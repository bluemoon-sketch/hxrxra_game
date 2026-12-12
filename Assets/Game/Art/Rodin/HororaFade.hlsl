#ifndef HORORA_FADE_INCLUDED
#define HORORA_FADE_INCLUDED
float4 _HororaFadeCamera;

void ClipHorora(float4 positionCS) {
    // Only the gameplay eye fades. The mirror has its own viewpoint.
    float3 delta = _WorldSpaceCameraPos - _HororaFadeCamera.xyz;
    if (_HororaFadeCamera.w <= 0 || dot(delta,delta) > 0.0001) return;
    // All layers must reject exactly the same pixels, including held equipment.
    // Normal depth testing keeps only the nearest surface on the remaining pixels.
    float threshold = InterleavedGradientNoise(floor(positionCS.xy), 0);
    clip(threshold - _HororaFadeCamera.w);
}
#endif
