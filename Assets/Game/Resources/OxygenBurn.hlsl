#ifndef HORORA_OXYGEN_BURN
#define HORORA_OXYGEN_BURN
float _BurnAge;

float BurnHash(float3 p){
    p=frac(p*float3(.1031,.1030,.0973));
    p+=dot(p,p.yxz+33.33);
    return frac((p.x+p.y)*p.z);
}
float BurnNoise(float3 p){
    float3 i=floor(p),u=frac(p);
    u=u*u*(3-2*u);
    float4 a=float4(BurnHash(i),BurnHash(i+float3(1,0,0)),
                    BurnHash(i+float3(0,1,0)),BurnHash(i+float3(1,1,0)));
    i.z+=1;
    float4 b=float4(BurnHash(i),BurnHash(i+float3(1,0,0)),
                    BurnHash(i+float3(0,1,0)),BurnHash(i+float3(1,1,0)));
    float4 c=lerp(a,b,u.z);
    return lerp(lerp(c.x,c.y,u.x),lerp(c.z,c.w,u.x),u.y);
}
// The head and extremities catch first. Irregular islands of the gown linger.
float BurnTime(float3 p){
    float3 q=p+float3(.52,1.73,.19);
    float n=.53*BurnNoise(q*4.7)+.29*BurnNoise(q*13.6)+.18*BurnNoise(q*41);
    float core=saturate(1-length((p-float3(0,.16,.05))*float3(1.42,1,1.05)));
    return .02+.89*saturate((n-.5)*1.68+.22+.52*core);
}
float BurnMask(float3 local){
    float edge=BurnTime(local)-_BurnAge;
    clip(edge);
    return edge;
}
#endif
