Shader "Hidden/Horora/HospitalLowHealth" {
    Properties { _MainTex ("Texture",2D)="white"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment LowHealth
            #include "UnityCG.cginc"
            float4 _Bloom; // strength, ECG beat, game time, aspect

            float hash(float2 cell) {
                float3 v=frac(cell.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }

            float mist(float2 p) {
                float2 cell=floor(p),t=frac(p);
                t=t*t*(3-2*t);
                float lo=lerp(hash(cell),hash(cell+float2(1,0)),t.x);
                float hi=lerp(hash(cell+float2(0,1)),hash(cell+1),t.x);
                return lerp(lo,hi,t.y)-.5;
            }

            half4 LowHealth(v2f_img i) : SV_Target {
                float2 p=i.uv*2-1;
                float side=max(abs(p.x),abs(p.y));
                float radius=lerp(side,length(p),.45);
                if(radius<.54) return 0;

                // Keep the rim anchored while the inner wisps breathe and drift independently.
                float beat=_Bloom.y;
                float2 pos=p*float2(_Bloom.w,1)*2.7;
                float2 drift=_Bloom.z*float2(.072,.115);
                float broad=mist(pos+drift);
                float warp=mist(pos*2.6-drift.yx+1.8*broad);
                float detail=mist(pos*6.6+drift+warp);
                float fog=.5*broad+.28*warp+.14*detail+.08*mist(pos*16-drift);
                radius-=(1-beat)*.055*(1-smoothstep(.75,1.12,radius));
                float soft=smoothstep(.677,1.167,radius+fog*.31);
                float veil=smoothstep(.76,1.12,radius+fog*.44);
                float glow=smoothstep(.84,1.08,radius+fog*.12);
                float rim=smoothstep(.90,1,side);
                float alpha=saturate(soft*.55+veil*(.28+fog*.48)+rim*.15);
                float3 red=float3(.61+.17*glow+fog*.30-.165*rim,.02+.02*veil,.051+.027*veil);
                return half4(red,alpha*_Bloom.x*(.80+.20*beat));
            }
            ENDCG
        }
    }
}
