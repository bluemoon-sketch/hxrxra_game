#ifndef HORORA_SPIDER_EYES
#define HORORA_SPIDER_EYES

TEXTURE2D(_SpiderOrbit);
SAMPLER(sampler_SpiderOrbit);
float _SpiderEyes;
float4x4 _SpiderFace;

// The eye centres define a common horizontal axis. Limit the projection in
// depth as well as in the image plane to exclude hair and the back of the head.
half3 SpiderEyes(half3 baseColor, half3 albedo, float3 world, float3 viewDir){
    float3 f=mul(_SpiderFace,float4(world,1)).xyz;
    bool left=f.x>12;
    float3 q=f-(left?float3(50.5,76.2,-7):float3(-23,82,5.8));
    [branch] if(any(abs(q)>float3(39,35,28)))return baseColor;
    // Intersect the view ray with the same lid plane on both sides of
    // the nose. The scan has a particularly steep ridge over the right eye.
    const float3 right=float3(.9822,-.0775,-.1710);
    const float3 up=float3(.119,.961,.249);
    const float3 normal=cross(right,up);
    float depth=dot(q,normal);
    float3 v=normalize(mul((float3x3)_SpiderFace,viewDir));
    float3 hit=q-.50*v*clamp(depth,-5,5)/max(.56,dot(v,normal));
    float2 plane=float2(dot(hit,right),dot(hit,up));
    // The portrait includes the wet rims, eyelid folds and surrounding skin.
    // The two irises sit at 23.3% and 76.9% of the strip width.
    float2 uv=float2(left?.233:.769,.50)+plane*float2(-.0084,.020);
    float radius=length(plane/float2(27,22));
    float mask=(1-smoothstep(.61,1,radius))*(1-smoothstep(6,15,abs(depth)));
    half3 painted=SAMPLE_TEXTURE2D_BIAS(_SpiderOrbit,sampler_SpiderOrbit,uv,-.35).rgb;
    // Reapply scene lighting without printing the old scan over the whites.
    const half3 luma=half3(.27,.6,.13);
    float lum=dot(baseColor,luma)/max(.018,dot(albedo,luma));
    float light=min(1.5,.84*lum+.046*smoothstep(0,.04,lum));
    return lerp(baseColor,painted*light,mask);
}
#endif
