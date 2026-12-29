#ifndef SUHYEON_SERUM
#define SUHYEON_SERUM
#include "../OxygenBurn.hlsl"

// xyz = the core of the fallen body. w = seconds since the injection.
float4 _Serum;
float PeelTime(float3 p) {
    float islands=.64*BurnNoise(6.3*p)+.26*BurnNoise(22*p)+.1*BurnNoise(76*p);
    float distal=saturate(length(p*float3(.83,1.3,.83)));
    return 2.64-1.19*distal+.59*(islands-.5);
}
float SerumEdge(float3 world) {
    float edge=PeelTime(world-_Serum.xyz)-_Serum.w;
    clip(edge);
    return edge;
}

half3 SerumSkin(float3 p,float edge,float facing,half3 skin) {
    float t=_Serum.w;
    float n=BurnNoise(p*9);
    float flow=length(p)+.19*(n-.5);
    float surge=1-smoothstep(.01,.24,abs(flow-(t-.08)*1.7));
    surge+=1-smoothstep(.01,.29,abs(flow-(t-.86)*1.9));
    float veins=abs(BurnNoise(p*5.3+1.32*n+.48*BurnNoise(p*27)+.11*BurnNoise(p*83))-.49);
    float thread=exp2(-90*veins)+.22*exp2(-15*veins);
    float rim=pow(1-saturate(abs(facing)),3);
    float charge=smoothstep(.1,1.75,t);
    float heat=exp2(-10*edge);
    half3 inner=half3(.94,.085,.055);
    half3 gold=half3(1,.52,.19);
    half3 c=skin*(1-.57*charge);
    c+=lerp(inner,gold,charge)*((thread+.13*rim)*(.56*charge+2.4*surge)+.035*surge);
    c+=heat*(.47+rim+thread*2.2)*gold+half3(2.8,2.1,1.1)*exp2(-55*edge);
    return c;
}
#endif
