Shader "Hidden/Horora/SurgeonFumes" {
    SubShader {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _Center;
            float _Fade,_Radius;
            struct Varyings {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
            Varyings Vert(float3 p:POSITION,float2 uv:TEXCOORD0){
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=uv;
                return o;
            }
            float hash(float2 p){
                float3 a=frac(p.xyx*float3(.1031,.103,.0973));
                a+=dot(a,a.yzx+23.13);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p){
                float2 a=floor(p),b=frac(p);
                b=b*b*(3-2*b);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),
                            lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
            }
            half4 Frag(Varyings i):SV_Target{
                float3 delta=i.world-_Center;
                float2 p=(i.uv-.5)*2;
                float2 q=p*2.35+i.world.xz+float2(_Time.y*.27,-_Time.y*.51);
                float n=noise(q+noise(q*1.6))*.65+noise(q*2.9)*.24+noise(q*6.7)*.11;
                float density=saturate((.9-length(p)+.56*(n-.5))*1.45);
                density*=1-smoothstep(_Radius*.75,_Radius+.16,length(delta.xz));
                density*=1-smoothstep(.58,1.78,delta.y);
                return half4(lerp(half3(.025,.075,.014),half3(.39,.64,.054),n*n),
                             density*_Fade*(.15+.33*n));
            }
            ENDHLSL
        }
    }
}
