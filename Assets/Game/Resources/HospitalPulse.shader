Shader "Hidden/Horora/HospitalPulse" {
    Properties { _MainTex ("Texture",2D)="white"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Pulse
            #include "UnityCG.cginc"
            float _Phase;
            float4 _Ink;

            float stroke(float2 p,float2 a,float2 b) {
                float2 v=b-a;
                return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
            }

            float softWaves(float x) {
                float2 t=(x-float2(-16,18))/float2(3.3,5.5);
                return dot(float2(3,5.8),exp2(-t*t));
            }

            float trace(float2 p) {
                // One cycle. Round P and T waves either side of the sharp QRS.
                float2 a=float2(-9,0), b=float2(-5,-3), c=float2(-1,19);
                float2 d=float2(3,-11), e=float2(7,0);
                float dist=min(min(stroke(p,a,b),stroke(p,b,c)),min(stroke(p,c,d),stroke(p,d,e)));
                return min(dist,length(float2(max(0,min(p.x-a.x,e.x-p.x)),p.y-softWaves(p.x))));
            }

            half4 Pulse(v2f_img i) : SV_Target {
                float2 p=i.uv*float2(224,64)-float2(0,31);
                float aa=clamp(fwidth(p.x)*.6,.3,1.0);
                float beat=exp2(-18*min(_Phase,1-_Phase))+.34*exp2(-abs(_Phase-.195)*26);
                float x=p.x-208;
                float2 wave=float2((frac(x/90+_Phase+.5)-.5)*90,p.y);
                float dist=trace(wave);
                float fade=smoothstep(40,66,p.x)*(1-smoothstep(0,1,x));
                float light=fade*(.63+.37*saturate(1+x/140));
                float signal=(1-smoothstep(.85-aa,.85+aa,dist))*light;
                float glow=exp2(-.49*dist)*light;
                // Follow the actual tip, even along a nearly vertical stroke.
                float u=(frac(_Phase+.5)-.5)*90;
                float h=softWaves(u)-3*saturate((u+9)/4)+22*saturate((u+5)/4)
                    -30*saturate((u+1)/4)+11*saturate((u-3)/4);
                float tip=length(float2(x,p.y-h));
                float dotLight=exp2(-.26*tip*tip);

                // A heartbeat in sync with the newest spike at the right edge.
                float2 q=float2(abs(p.x-25),p.y)/(8.5+beat*1.25);
                float heart=length(q-float2(.43,.23))-.55;
                if(q.y<.23&&q.x+q.y<.66)heart=(q.x-q.y-.978)*.7071;
                heart*=9;
                float fill=1-smoothstep(-aa,aa,heart);
                float rim=1-smoothstep(.3,1.25,abs(heart+.4));

                float2 grid=abs(frac(float2(x,p.y)/9+.5)-.5)*9;
                float mesh=1-smoothstep(0,.75,min(grid.x,grid.y));
                float veil=smoothstep(0,20,p.x)*(1-smoothstep(202,224,p.x))*(1-smoothstep(9,31,abs(p.y)));
                float paper=veil*smoothstep(32,60,p.x);
                float shine=glow*.37+dotLight*.8+exp2(-.4*abs(heart))*(.15+.23*beat);
                float strength=max(signal,fill*(.70+.23*beat)+rim*.20);
                float3 rgb=float3(.009,.024,.034)+_Ink.rgb*(strength+shine+mesh*paper*.095);
                rgb+=dotLight*.65+signal*(.07+.10*beat);
                float alpha=saturate(veil*.64+strength+shine);
                // IMGUI composites directly onto the display after the camera pass.
                return half4(saturate(rgb),alpha*_Ink.a);
            }
            ENDCG
        }
    }
}
