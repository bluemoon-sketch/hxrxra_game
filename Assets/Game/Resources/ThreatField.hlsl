// Distances in metres. The fine outer blade stays on the hit boundary;
// only the wash behind it advances with the attack clock.
float threatLine(float d,float width,float aa){
    return 1-smoothstep(max(0,width-aa),width+aa,abs(d));
}
half4 ThreatField(float edge,float front,float accent,float t,float aa,float3 base,float3 rim,float3 core){
    float hot=smoothstep(.68,1,t);
    float inside=smoothstep(-aa,aa,edge);
    float blade=threatLine(edge-.021,.016,aa);
    float inset=threatLine(edge-.106,.009,aa)*accent;
    float halo=exp2(-abs(edge-.022)*10);
    float lit=1-smoothstep(-.15,.012,front);
    float wake=exp2(-abs(front)*7)*lit;
    float sweep=threatLine(front,.012,aa)*smoothstep(0,.09,t);
    float shine=saturate(blade*(.58+.42*hot)+.83*inset+.67*sweep);
    float3 c=lerp(base,rim,saturate(.65*halo+.62*wake+.14*hot));
    c*=1-.72*threatLine(edge-.068,.018,aa);
    c+=core*(.14+.34*hot)*halo*accent;
    c=lerp(c,core,shine);
    float alpha=.10+.09*lit+.05*hot+.45*halo+.28*wake+.68*blade+.46*inset+.38*sweep;
    return half4(c,inside*saturate(alpha));
}
