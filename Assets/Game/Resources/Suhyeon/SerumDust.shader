Shader "Hidden/Horora/SerumDust" {
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent"}
        Pass {
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Serum.hlsl"
            StructuredBuffer<float3> _Surface;
            struct Vary {float4 cs:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};

            Vary Vert(uint id:SV_VertexID) {
                Vary o=(Vary)0;
                uint k=id/6,v=id%6;
                float2 uv=float2(v==1||v==2||v==4?1:-1,v==2||v==4||v==5?1:-1);
                float t=_Serum.w;
                o.uv=uv;
                // A single soft lens bloom peaks during the change of silhouette.
                if(k==0){
                    float4 clipPos=TransformWorldToHClip(_Serum.xyz);
                    clipPos.xy+=uv*clipPos.w*float2(1.56,2.25);
                    #if UNITY_REVERSED_Z
                        clipPos.z=clipPos.w*.99;
                    #else
                        clipPos.z=clipPos.w*UNITY_NEAR_CLIP_VALUE;
                    #endif
                    o.cs=clipPos;
                    float b=exp2(-abs(t-2.19)*13);
                    o.color=half4(half3(1,.64,.36)*(b*3.1+.014*smoothstep(.7,1.7,t)*(1-smoothstep(2.4,3.2,t))),-1);
                    return o;
                }
                float3 p=_Surface[k-1];
                float r=BurnHash(p*18.5+.03*k),s=BurnHash(p.yzx*37.1+.63*k);
                float age=t-PeelTime(p-_Serum.xyz)+.06;
                float u=age/(.82+1.25*r);
                if(u<0||u>=1){o.cs=float4(-2,-2,0,1);return o;}
                float a=6.283*s;
                float3 dir=float3(cos(a),.34+r,sin(a));
                p+=dir*(.18*age+.24*(1-exp2(-7*age)));
                p.y+=age*age*.24;
                p.xz+=float2(sin(4*age+a),cos(3*age+a))*(.08*u);
                float radius=.007+.023*s*s;
                float defocus=1-smoothstep(.4,1.25,length(p-GetCameraPositionWS()));
                radius*=1+defocus*1.7;
                float2 offset=radius*uv;
                p+=UNITY_MATRIX_I_V._m00_m10_m20*offset.x+UNITY_MATRIX_I_V._m01_m11_m21*offset.y;
                o.cs=TransformWorldToHClip(p);
                float sparkle=.56+.44*sin(a+age*11);
                float fade=smoothstep(0,.08,age)*(1-smoothstep(.13,1,u))*(1-smoothstep(3.3,4.46,t));
                half3 tint=lerp(half3(1,.24,.06),half3(1,.85,.54),s);
                o.color=half4(tint*fade*(.4+1.2*sparkle)*(1-.83*defocus),defocus);
                return o;
            }

            half4 Frag(Vary i):SV_Target {
                float r=dot(i.uv,i.uv);
                if(i.color.a<0){
                    float veil=exp2(-5*r)+.45*exp2(-36*r)+.19*exp2(-95*abs(i.uv.y)-8*r);
                    return half4(i.color.rgb*veil,0);
                }
                float core=lerp(exp2(-74*r),.21*(1-smoothstep(.22,.36,r)),i.color.a);
                return half4(i.color.rgb*(core*2.8+.14*exp2(-5*r)),0);
            }
            ENDHLSL
        }
    }
}
