Shader "Hidden/Horora/SpiderAcid" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+13" }
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Mouth, _Bead, _Contact; // contact.w is time from impact
            struct Output {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                nointerpolation float3 data:TEXCOORD1; // layer, opacity, phase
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
                float3 right=UNITY_MATRIX_V[0].xyz, up=UNITY_MATRIX_V[1].xyz;
                float t=_Contact.w;
                float3 p=_Contact.xyz;
                Output o;
                o.uv=uv;
                if(t<0){
                    float fall=saturate(1+t/.42);
                    float3 side=cross(UNITY_MATRIX_V[2].xyz,float3(0,1,0));
                    side=dot(side,side)<1e-6?right:normalize(side);
                    float3 vertical=normalize(cross(side,UNITY_MATRIX_V[2].xyz));
                    if(q==0){
                        // The thin neck pinches off, then recoils into the mandibles.
                        float growth=saturate((t+1)/.58);
                        float recoil=smoothstep(0,.23,fall);
                        float3 end=lerp(_Bead.xyz,_Mouth.xyz,recoil);
                        p=lerp(_Mouth.xyz,end,uv.y*.5+.5)+side*uv.x*.018;
                        o.data=float3(0,1-recoil,growth);
                    }else{
                        float stretch=1.12+.38*sin(3.14159*fall)+.18*smoothstep(-1,-.42,t);
                        p=_Bead.xyz+_Bead.w*(side*uv.x+vertical*uv.y*stretch);
                        o.data=float3(1,1,fall);
                    }
                }else if(q==0){
                    p.xz+=uv*float2(.238,.20);
                    o.data=float3(2,1-smoothstep(2.08,3.35,t),0);
                }else{
                    float a=q*2.39996;
                    float h=hash(float2(q,9)), seed=hash(float2(32,q));
                    float2 dir=float2(cos(a),sin(a));
                    if(q<=12){
                        // Small ballistic splash, confined to the footprint of the burn.
                        float life=.12+.19*h;
                        float u=saturate(t/life);
                        p.xz+=dir*(.05+.145*seed)*u;
                        p.y+=4.905*t*max(0,life-t);
                        p+=(right*uv.x+up*uv.y)*(.003+.005*h)*(1-u*u);
                        o.data=float3(1,1-u*u,0);
                    }else if(q<=37){
                        float age=t*(1.85+1.4*h)+seed;
                        float bubble=frac(age);
                        float size=(.004+.011*seed)*smoothstep(0,.78,bubble);
                        p.xz+=dir*(.022+.128*sqrt(h))*(1-exp(-10*t));
                        p.y+=size*.36;
                        p+=(right*uv.x+up*uv.y)*size;
                        float fizz=smoothstep(.015,.15,t)*(1-smoothstep(1.15,2,t));
                        o.data=float3(3,fizz*(1-smoothstep(.8,1,bubble)),bubble);
                    }else{
                        // Three separate, vertical plumes, with the bases planted in the wet patch.
                        float index=q-38;
                        float rise=saturate((t-.03-.065*index)*1.65);
                        float height=(.28+.145*h)*rise;
                        p.xz+=dir*(.025+.055*seed);
                        p.y+=height*(uv.y*.5+.5);
                        p+=right*(.094*uv.x+.023*uv.y);
                        o.data=float3(4,rise*(1-smoothstep(1.34+index*.12,2.16,t)),h*21);
                    }
                }
                o.pos=TransformWorldToHClip(p);
                return o;
            }

            half4 Burn(float2 uv,float opacity){
                float t=_Contact.w;
                float grain=noise(uv*63);
                float dist=length(uv)+.23*(noise(uv*5)-.5)+.11*(noise(uv*17)-.5)+.048*(grain-.5);
                float radius=.14+.675*(1-exp(-9*t));
                float depth=radius-dist;
                clip(depth+.048);
                float alpha=opacity*smoothstep(-.045,.045,depth);
                // Wet, scalloped leading edge, eating its way outwards from a darkening core.
                float heat=1-smoothstep(.83,1.95,t);
                float foam=noise(uv*24+float2(.8,-1.2)*t);
                float edge=1-smoothstep(.012,.105,abs(depth-.084));
                float wet=1-smoothstep(.035,.35,depth-.14+.41*saturate(t)-.19*foam);
                float ring=1-smoothstep(.006,.046,abs(depth-.105));
                float3 charred=float3(.002,.0023,.0015)+float3(.023,.015,.009)*grain*grain*edge;
                float3 green=lerp(float3(.015,.071,.003),float3(.22,.50,.022),foam*foam);
                float3 color=charred+heat*(green*(wet+.37*edge)+ring*float3(.23,.46,.036)*grain);
                color+=heat*edge*smoothstep(.61,.87,foam)*float3(.43,.72,.25);
                return half4(color*alpha,alpha);
            }

            half4 Frag(Output i):SV_Target{
                float layer=i.data.x,alpha=i.data.y,phase=i.data.z;
                float2 uv=i.uv;
                float3 color;
                if(layer==2)return Burn(uv,alpha);
                if(layer==4){
                    float h=uv.y*.5+.5;
                    float2 flow=float2(uv.x*2+phase,h*3.4-_Contact.w*2.05);
                    float curl=noise(flow*.81)+.32*noise(flow*2.6)-.66;
                    float x=uv.x+(.24+.8*h)*curl;
                    float haze=noise(flow*1.4+curl)+.45*noise(flow*3.1);
                    float width=.085+.43*h;
                    alpha*=.39*exp(-x*x/(width*width))*smoothstep(.23,1.04,haze);
                    alpha*=smoothstep(0,.075,h)*(1-smoothstep(.23,1,h))*(1-smoothstep(.77,1,abs(uv.x)));
                    color=float3(.46,.56,.435);
                }else if(layer==0){
                    float y=.5+.5*uv.y;
                    float width=lerp(.48,.13,phase)+.54*pow(1-y,5)+.72*pow(y,5);
                    float x=uv.x/width;
                    alpha*=1-smoothstep(.72,1,abs(x));
                    color=lerp(float3(.036,.19,.006),float3(.46,.88,.11),1-abs(x));
                }else{
                    if(layer==1)uv.x*=1+.36*max(0,uv.y);
                    float d=dot(uv,uv);
                    clip(1-d);
                    float rim=smoothstep(.36,1,d);
                    float gleam=exp(-46*dot(uv+float2(.31,-.43),uv+float2(.31,-.43)));
                    color=lerp(float3(.052,.23,.005),float3(.46,.86,.044),saturate(.35-.55*uv.y+.42*rim));
                    color+=gleam*float3(1.4,1.6,.95)+.14*rim;
                    if(layer==3){
                        alpha*=.23+.77*rim+.56*gleam;
                        color*=.82+.38*phase;
                    }
                    alpha*=1-smoothstep(.84,1,d);
                }
                alpha=saturate(alpha);
                return half4(color*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
