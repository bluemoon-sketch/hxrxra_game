Shader "Hidden/Horora/MatronBlood" {
    Properties { _MainTex ("Texture",2D)="white"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Blood
            #include "UnityCG.cginc"
            float _Age, _Aspect, _Seed;
            float2 hash22(float2 p){
                float3 a=frac(float3(p.xyx)*float3(.1031,.1030,.0973)+_Seed);
                a+=dot(a,a.yzx+33.33);
                return frac((a.xx+a.yz)*a.zy);
            }
            // Larger beads run down the glass. Thin trails stay pinned where they hit.
            float3 spray(float2 uv,float density,float flow){
                float2 cell=uv*density;
                float2 id=floor(cell);
                float2 h=hash22(id);
                float2 k=hash22(id+71.4);
                float delay=.03+.13*h.y;
                float t=max(0,_Age-delay);
                float size=(.034+.181*k.x*k.x)*smoothstep(0,.05,t);
                float2 q=frac(cell)-(.25+.5*h);
                float drip=flow*min(.39,t*t*.091)*k.x;
                q.x+=.017*sin(q.y*21+h.y*13);
                q.y+=drip;
                float2 norm=q/float2(.92,1.1);
                float d=length(norm);
                float aa=max(.004,fwidth(d));
                float wet=1-smoothstep(size-aa,size+aa,d);
                float trail=1-smoothstep(.012,.048,abs(q.x));
                trail*=smoothstep(.01,.09,q.y)*(1-smoothstep(drip,drip+.024,q.y));
                float occ=step(.24,k.y)*smoothstep(0,.02,t);
                float shine=1-smoothstep(.009,.032,length(norm-size*float2(-.43,.54)));
                return float3(max(wet,trail*.57),shine*wet,wet*saturate(d/max(size,.001)))*occ;
            }
            half4 Blood(v2f_img i):SV_Target{
                float2 uv=(i.uv-.5)*float2(_Aspect,1);
                float flash=exp(-8*_Age);
                float radius=length(uv);
                float2 p=uv/(.73+.27*smoothstep(0,.16,_Age));
                float3 drops=spray(p,5.3,1)+spray(p+12.37,12.7,.4)*.8+spray(p+1.7,33,0)*.56;
                float edges=smoothstep(.21,.73,radius);
                float wet=saturate(drops.x)*(.20+.8*edges);
                float smear=edges*(.32*exp(-1.65*_Age)+.19*flash);
                float alpha=saturate(.84*wet+smear+.31*flash)*(1-smoothstep(.85,3.45,_Age));
                float3 tint=lerp(float3(.44,.007,.011),float3(.125,.001,.005),saturate(wet+.32*drops.z));
                tint+=float3(.35,.1,.072)*min(1,drops.y)*.72;
                return half4(tint,alpha);
            }
            ENDCG
        }
    }
}
