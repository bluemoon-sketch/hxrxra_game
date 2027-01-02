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
            float4 _Toxin; // remaining intensity, damage pulse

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
                alpha*=_Bloom.x*(.80+.20*beat);
                if(_Toxin.x<=0) return half4(red,alpha);

                // Rising vapour along the sides. Leave the top and bottom red in critical health.
                float pulse=_Toxin.y*_Toxin.y;
                float breath=.5+.5*sin(_Bloom.z*3.5);
                float2 plume=pos*float2(2.8,1.25)-float2(0,_Bloom.z*.58);
                float curl=mist(plume+float2(1.6*warp,broad));
                float haze=.58*curl+.42*fog;
                float edge=lerp(side,length(p),.24)+haze*.37+breath*.025+pulse*.052;
                float fringe=smoothstep(.72,1.09,edge);
                float sideLight=smoothstep(-.28,.23,abs(p.x)-abs(p.y));
                float coverage=lerp(1,sideLight,saturate(_Bloom.x*4));
                float density=_Toxin.x*coverage*(fringe*(.46+.11*breath+.19*pulse)+.13*rim);
                float light=saturate(.36+1.5*haze+.26*pulse+.15*detail);
                float3 green=lerp(float3(.026,.19,.12),float3(.61,.93,.19),light);
                float combined=alpha*(1-density)+density;
                return half4(lerp(red,green,density/max(combined,.0001)),combined);
            }
            ENDCG
        }
    }
}
