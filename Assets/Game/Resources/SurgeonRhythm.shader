Shader "Hidden/Horora/SurgeonRhythm" {
    Properties { _MainTex ("Texture",2D)="white"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Rhythm
            #include "UnityCG.cginc"

            // Everything is measured in the same 1280 x 720 reference space as the HUD.
            float4 _Beat; // scan position, successful inputs, missed, feedback
            float4 _Track; // length, first beat, stride, tolerance
            float4 _Direction;
            float _LastDirection;
            static const float3 coral=float3(1,.39,.40);
            static const float3 mint=float3(.34,1,.81);
            static const float3 pearl=float3(1,.965,.89);
            static const float3 silver=float3(.75,.83,.87);
            static const float3 danger=float3(1,.13,.22);
            static const float3 ink=float3(.026,.041,.059);

            float stroke(float2 p,float2 a,float2 b){
                float2 v=b-a;
                return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
            }
            float mask(float d,float aa){return saturate(.5-d/aa);}
            void paint(inout float4 c,float3 tint,float amount){
                c=lerp(c,float4(tint,1),saturate(amount));
            }
            float arrow(float2 p,float direction){
                if(direction==1)p=float2(p.y,-p.x);
                if(direction==2)p=-p;
                if(direction==3)p=float2(-p.y,p.x);
                p.x=abs(p.x);
                return min(stroke(p,float2(0,7),float2(0,-7)),stroke(p,float2(0,-7),float2(6.5,-.5)));
            }

            half4 Rhythm(v2f_img i):SV_Target {
                float2 p=(i.uv-float2(.5,.5))*float2(800,-208);
                float aa=max(.5,fwidth(p.x)*1.12);
                float x=p.x, y=p.y;
                float width=_Track.x, stepX=width*_Track.z, halfZone=width*_Track.w;
                float index=clamp(floor(x/stepX+2.5),0,4);
                float beat=_Track.y+index*_Track.z;
                float u=x-(beat-.5)*width;
                float d=abs(u);
                float scan=(_Beat.x-.5)*width;
                float delta=x-scan;
                bool failed=_Beat.z>.5, perfect=_Beat.y>=5;
                bool done=index<_Beat.y, miss=failed&&index==_Beat.y, next=!failed&&index==_Beat.y;
                bool hot=next&&abs(_Beat.x-beat)<=_Track.w;
                float flash=index==_Beat.y-(failed?0:1)?_Beat.w:0;
                float travel=1-flash*flash;
                float3 accent=miss?danger:done?mint:next?coral:silver;
                // Soft contrast under the symbols falls away completely at the edges.
                float fade=1-smoothstep(width*.5-22,396,abs(x));
                float4 col=float4(0,0,0,.56*fade*(1-smoothstep(4,102,abs(y-6))));

                // Patient monitor trace. Each completed beat leaves a small QRS complex.
                float v=y-50;
                float trace=abs(v);
                if(done&&d<17){
                    float a=stroke(float2(u,v),float2(-17,0),float2(-9,0));
                    a=min(a,stroke(float2(u,v),float2(-9,0),float2(-5,3)));
                    a=min(a,stroke(float2(u,v),float2(-5,3),float2(-1,-12)));
                    a=min(a,stroke(float2(u,v),float2(-1,-12),float2(4,8)));
                    a=min(a,stroke(float2(u,v),float2(4,8),float2(10,0)));
                    trace=min(a,stroke(float2(u,v),float2(10,0),float2(17,0)));
                }
                float3 signal=failed?danger:mint;
                float passed=perfect?1:mask(delta,aa);
                float3 beam=lerp(silver,signal,passed);
                float rail=1-smoothstep(width*.5-8,width*.5+12,abs(x));
                float power=(.46+.54*passed)*rail;
                // Fine subdivisions in the dead space between beats.
                float tick=abs(frac(u*12/stepX+.5)-.5)*stepX/12;
                float hatch=mask(max(tick-.52,abs(v)-2.5),aa)*step(halfZone+4,d);
                paint(col,beam,hatch*power*.55);
                paint(col,ink,mask(trace-2,aa)*rail*.88);
                col.rgb+=beam*.37*exp2(-.52*trace)*power;
                paint(col,beam,mask(trace-.86,aa)*power);

                // The end stops, not the animated halo, bound the actual timing interval.
                if(!done){
                    float region=mask(d-halfZone,aa);
                    float strength=hot?1:next||miss?.85:.5;
                    paint(col,accent,region*mask(abs(v)-4,aa)*strength*(hot?.85:.36));
                    paint(col,accent,region*mask(abs(v)-1.1,aa)*strength);
                    float edge=abs(d-halfZone+1);
                    paint(col,accent,mask(max(edge-1,abs(v)-6),aa)*strength);
                    paint(col,pearl,mask(max(d-.8,abs(v)-3.5),aa)*strength);
                }

                // A single dial combines the directional cue and the key. A cleared key retracts.
                float2 q=float2(u,y+8);
                if(miss)q.x+=sin(flash*19)*flash*4;
                float r=length(q);
                float radius=done?16+flash*15:next||miss?35:30;
                float rim=abs(r-radius);
                float3 face=lerp(ink,float3(.105,.143,.18),saturate(.4-q.y/56));
                if(hot)face=lerp(float3(1,.56,.48),pearl,saturate(.72-q.y/42));
                if(miss||done)face=lerp(ink,accent,.13+.39*flash);
                float light=hot?1:next?.68:miss||done?.28+.5*flash:.08;
                paint(col,ink,mask(r-radius-3,aa)*.72);
                paint(col,face,mask(r-radius,aa)*.96);
                col.rgb+=accent*light*.65*exp2(-.28*rim);
                paint(col,hot?pearl:accent,mask(rim-(next?1.6:1),aa)*(next||miss||done?1:.78));
                if(next){
                    float close=saturate((beat-_Beat.x-_Track.w)/.085);
                    float ring=abs(r-radius-5-13*close);
                    float arc=smoothstep(.58,.62,abs(q.x)/max(1,r));
                    paint(col,hot?pearl:coral,mask(ring-1,aa)*arc*(.95-.48*close));
                }
                if(done||miss){
                    float2 z=q/(done?1+flash*.46:1.48);
                    float mark=done?min(stroke(z,float2(-7,0),float2(-2,5)),stroke(z,float2(-2,5),float2(8,-6))):
                        stroke(abs(z),float2(0,0),float2(7,7));
                    paint(col,lerp(accent,pearl,flash),mask(mark-1.6,aa));
                    if(flash>0){
                        float wave=abs(r-32-17*travel);
                        col.rgb+=accent*flash*(.65*mask(wave-1,aa)+.32*exp2(-.32*wave));
                    }
                }else{
                    float dir=index==4?_LastDirection:_Direction[(int)min(index,3)];
                    float shape=arrow(q+float2(0,next?16:14),dir);
                    paint(col,hot?ink:accent,mask(shape-1.6,aa));
                }

                if(!perfect){
                    // Small bright needle and its reflection stay below the letters.
                    float2 tip=float2(delta,v);
                    float dist=length(tip);
                    col.rgb+=(failed?danger:pearl)*.96*exp2(-.18*dist);
                    float needle=max(abs(delta)-1.45,abs(v)-13);
                    float diamond=abs(delta)+abs(v)-6;
                    paint(col,ink,mask(min(needle,diamond)-1.4,aa));
                    paint(col,failed?danger:pearl,mask(min(needle,diamond),aa));
                    paint(col,pearl,mask(dist-2.2,aa));
                }else{
                    col.rgb+=mint*exp2(-.13*abs(v))*rail*_Beat.w*.62;
                }
                if(failed&&index>_Beat.y)col*=1-.58*smoothstep(.5,1,saturate((x-(_Beat.y-2)*stepX)/stepX));
                return saturate(col);
            }
            ENDCG
        }
    }
}
