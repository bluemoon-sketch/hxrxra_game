Shader "Hidden/Horora/StaffBadge" {
    Properties {
        _MainTex ("Print",2D)="white"{}
        _Finish ("Metallic (R), Smoothness (A)",2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Laminate
            sampler2D _MainTex;
            sampler2D _Finish;
            float4x4 _ObjectToClip, _Orientation;
            struct Surface {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 offset : TEXCOORD2;
            };
            Surface Project(float4 vertex : POSITION, float2 uv : TEXCOORD0, float3 normal : NORMAL) {
                Surface o;
                o.position=mul(_ObjectToClip,vertex);
                o.uv=uv;
                o.normal=normalize(mul((float3x3)_Orientation,normal));
                o.offset=mul(_Orientation,vertex).xy;
                return o;
            }
            half4 Laminate(Surface i) : SV_Target {
                float3 n=normalize(i.normal);
                float3 light=normalize(float3(-.32,.54,-1));
                float diffuse=saturate(dot(n,light));
                float3 halfVector=normalize(light+normalize(float3(-i.offset,-.32)));
                float glint=pow(saturate(dot(n,halfVector)),80);
                half3 ink=tex2D(_MainTex,i.uv).rgb;
                half2 finish=tex2D(_Finish,i.uv).ra;
                half3 glaze=ink*(.52+.48*diffuse)+half3(.15,.17,.18)*glint;
                if(finish.x>0){
                    // Two broad light sources reflected in the rolled metal ends.
                    float3 r=reflect(float3(0,0,1),n);
                    float key=dot(r,normalize(float3(-.83,.43,-.35)));
                    float rim=dot(r,normalize(float3(.94,-.1,.32)));
                    float soft=pow(saturate(key),6);
                    float sheen=pow(saturate(key),48)+.7*pow(saturate(rim),30);
                    float edge=pow(saturate(1-abs(n.z)),3);
                    half3 brass=ink*(.32+.65*diffuse+.87*soft+.54*edge)
                              +half3(1,.81,.55)*(.06*glint+.8*finish.y*sheen)*saturate(ink.r*3);
                    glaze=lerp(glaze,brass,saturate(2*finish.x));
                }
                return half4(glaze,1);
            }
            ENDHLSL
        }
    }
}
