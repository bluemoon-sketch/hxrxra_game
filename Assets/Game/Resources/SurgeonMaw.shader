Shader "Ponyeo/SurgeonMaw" {
    Properties {
        _BaseMap("Tissue",2D)="white"{}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct V {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 viewNormal:TEXCOORD1;
            };
            V vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD1){
                V o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                o.viewNormal=TransformWorldToViewDir(TransformObjectToWorldNormal(n,false),false);
                return o;
            }
            half4 frag(V i):SV_Target{
                // The surgical key follows the view. Keep its reflection off the throat.
                if(i.uv.y>1.5){
                    float u=i.uv.y-2;
                    float3 n=normalize(i.viewNormal);
                    float diffuse=saturate(dot(n,float3(-.32,.64,.70)));
                    float sheen=pow(saturate(dot(n,float3(-.16,.31,.937))),22);
                    float seed=frac(i.uv.x*.618);
                    half3 enamel=lerp(half3(.44,.285,.15),half3(.83,.72,.51),.65*u+.35*seed);
                    float grain=sin(15*n.x+4*u+9*seed)*sin(9*n.y+5*u);
                    half3 tooth=lerp(half3(.081,.009,.013),enamel,smoothstep(.23,.6,u+.018*grain));
                    float shade=i.uv.x<11.5?1:i.uv.x<23.5?.63:i.uv.x<35.5?.41:.22;
                    return half4((tooth*(.38+.65*diffuse+.031*grain)+.19*sheen)*shade,1);
                }
                float2 p=i.uv;
                float r=length(p);
                half3 tissue=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,.45+p*.32).rgb;
                float folds=sin(44*r+9*tissue.r+1.3*sin(p.y*14)*sin(p.x*11));
                half3 lining=tissue*half3(.91,.68,.61)*(.77+.23*folds);
                half3 cavity=lerp(half3(.003,.0004,.001),lining,smoothstep(.22,1,r));
                return half4(cavity,1);
            }
            ENDHLSL
        }
    }
}
