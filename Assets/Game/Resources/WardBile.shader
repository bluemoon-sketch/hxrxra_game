Shader "Hidden/Horora/WardBile" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+12" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // First 32 quads form a flat, clipped fan. Each glob then has 32 spray quads.
            float4 _Globs[48],_Velocity[48],_Rim[32],_Stain,_Spread;
            struct Output {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 data:TEXCOORD1; // seed, opacity, layer (floor / core / spray / mist)
            };
            float hash(float2 p){
                float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float noise(float2 p){
                float2 b=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(b),hash(b+float2(1,0)),f.x),
                    lerp(hash(b+float2(0,1)),hash(b+1),f.x),f.y);
            }
            Output Vert(uint id:SV_VertexID){
                uint q=id/6,k=id%6;
                float2 uv=float2(k==1||k==2||k==4,k==2||k==4||k==5)*2-1;
                Output o;
                if(q<32){
                    o.uv=(k==1?_Rim[q].xz:k==2?_Rim[(q+1)%32].xz:float2(0,0))*step(.001,_Spread.y);
                    o.pos=TransformWorldToHClip(_Stain.xyz+float3(o.uv.x,0,o.uv.y)*_Stain.w);
                    o.data=0;
                    return o;
                }
                uint i=(q-32)/32,j=(q-32)%32;
                float4 b=_Globs[i],v=_Velocity[i];
                float seed=floor(b.w), progress=2*frac(b.w);
                float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
                float a=hash(float2(seed,j))*6.283;
                float bias=hash(float2(seed+8,j+31)), size=hash(float2(j+17,seed+2));
                float3 p=b.xyz,velocity=v.xyz;
                float r,opacity,layer;
                if(v.w>0){
                    // Ballistic crown of droplets, ejected along the surface normal.
                    float t=v.w;
                    float3 x=abs(v.y)>.9?float3(1,0,0):normalize(cross(v.xyz,float3(0,1,0)));
                    float3 radial=x*cos(a)+cross(x,v.xyz)*sin(a);
                    velocity=radial*(.57+3.04*bias)+v.xyz*(.44+1.83*size);
                    velocity.y+=.41+.55*(1-abs(v.y));
                    p+=velocity*t;
                    p.y-=5.6*t*t;
                    velocity.y-=11.2*t;
                    layer=j<4?3:2;
                    r=j<4?.09+.32*t:.005+.021*size*size;
                    opacity=(j<4?.24:.83)*(1-smoothstep(.13,.49,t));
                }else{
                    // Scatter in the plane perpendicular to travel, so the arc holds from any camera.
                    float3 axis=normalize(v.xyz),x=normalize(cross(axis,float3(0,1,0)));
                    float3 radial=x*cos(a)+cross(axis,x)*sin(a);
                    float spread=.018+progress*(.29+.16*progress);
                    float pulse=(.82+.19*sin(seed*.53)+.12*sin(seed*1.76))*(1-.62*smoothstep(41,48,seed));
                    if(j==0){
                        layer=1;
                        r=(.054+.16*progress)*pulse;
                        opacity=.92-.39*progress;
                    }else{
                        layer=j<4?3:2;
                        p+=radial*(.12+bias*bias)*spread-v.xyz*(.016*size);
                        p.y-=.26*progress*progress*bias;
                        r=j<4?.045+.21*progress:(.004+.019*size*size)*pulse;
                        opacity=j<4?.22:.42+.46*size;
                    }
                }
                float2 flow=float2(dot(velocity,right),dot(velocity,up));
                float speed=length(flow);
                flow=speed>.001?flow/speed:float2(1,0);
                float stretch=1+saturate(speed/8)*(layer==1?1.48:1.34*bias);
                float3 dx=(flow.x*right+flow.y*up)*stretch;
                float3 dy=flow.x*up-flow.y*right;
                o.pos=TransformWorldToHClip(p+(dx*uv.x+dy*uv.y)*r);
                o.uv=uv;
                o.data=float3(bias,opacity,layer);
                return o;
            }

            half4 Puddle(float2 uv){
                float t=_Spread.x;
                float extent=.09+.88*(1-exp(-5*t));
                float d=length(uv);
                clip(extent-d);
                float2 dir=uv/max(.001,d);
                float ripple=noise(dir*14+3);
                float coarse=noise(uv*7),fine=noise(uv*43),flecks=noise(uv*105);
                float dist=d/extent+.21*(coarse-.5)+.19*(ripple-.5)+.1*(fine-.5);
                float pool=1-smoothstep(.41,.58,dist);
                float froth=(1-smoothstep(.05,.26,abs(dist-.58)))*smoothstep(.36,.82,.59*fine+.41*flecks);
                float beads=smoothstep(.68,.82,fine*.63+flecks*.37)*(1-smoothstep(.56,.91,dist));
                float ring=1-smoothstep(.006,.052,abs(dist-.62+.065*sin(24*d-11*t)));
                froth=saturate(froth+ring*.47*fine+beads);
                float3 mud=lerp(float3(.036,.021,.009),float3(.22,.135,.024),coarse*.68+fine*.32);
                float3 color=lerp(mud,float3(.48,.56,.51),froth);
                float alpha=saturate(pool*.92+froth*1.43)*smoothstep(0,.64,_Spread.y)*(1-smoothstep(.83,1,d/extent));
                return half4(color*alpha,alpha);
            }
            half4 Frag(Output i):SV_Target{
                if(i.data.z<.5)return Puddle(i.uv);
                float2 uv=i.uv;
                float seed=i.data.x,d=dot(uv,uv);
                clip(1-d);
                float3 color;
                float alpha=i.data.y;
                if(i.data.z>1.5&&i.data.z<2.5){
                    float gleam=pow(saturate(1-dot(uv-float2(.25,.32),uv-float2(.25,.32))),9);
                    color=lerp(float3(.11,.085,.033),float3(.66,.74,.68),seed)+.46*gleam;
                    alpha*=1-smoothstep(.18,1,d);
                }else{
                    float2 p=uv*float2(3,5)+seed*48;
                    float grain=noise(p)*.56+noise(p*3.7)*.29+noise(p*9)*.15;
                    color=lerp(float3(.046,.033,.009),float3(.45,.52,.44),smoothstep(.3,.84,grain+.09*uv.y));
                    alpha*=saturate(grain*2.6-.44)*(1-smoothstep(.04,1,d+.56*(grain-.5)));
                }
                alpha*=smoothstep(.18,.68,i.pos.w);
                return half4(color*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
