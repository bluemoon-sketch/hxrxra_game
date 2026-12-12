Shader "Hidden/Horora/Dispensary Tray" {
    Properties { _MainTex ("Bottle",2D)="white"{} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass {
            Name "Contact"
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Contact
            #pragma fragment Shadow
            float4x4 _ToScreen;
            float4 _Foot;
            struct Quad { float4 vertex:SV_POSITION; float2 p:TEXCOORD0; };
            Quad Contact(uint id:SV_VertexID){
                Quad o;
                float2 corner=float2(id==1||id==4||id==5,id==2||id==3||id==5);
                o.p=(corner*2-1)*2.3;
                float2 footPosition=_Foot.xy+o.p*float2(1,_Foot.w)*_Foot.z;
                o.vertex=mul(_ToScreen,float4(footPosition,0,1));
                return o;
            }
            half4 Shadow(Quad i):SV_Target{
                float2 p=i.p;
                float2 q=p-float2(.29,.12);
                float a=.63*exp2(-dot(q,q)*1.3)+.74*(1-smoothstep(.55,1.1,length(p)));
                return half4(.001,.002,.002,saturate(a));
            }
            ENDHLSL
        }
        Pass {
            Name "Glass"
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment LightBottle
            sampler2D _MainTex;
            float4x4 _ObjectToClip, _Orientation;
            struct Surface { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; };
            Surface Project(float4 vertex:POSITION,float2 uv:TEXCOORD0,float3 normal:NORMAL){
                Surface o;
                o.position=mul(_ObjectToClip,vertex);
                o.uv=uv;
                o.normal=normalize(mul((float3x3)_Orientation,normal));
                return o;
            }
            half4 LightBottle(Surface i):SV_Target{
                float3 n=normalize(i.normal);
                half3 base=tex2D(_MainTex,i.uv).rgb;
                float diffuse=saturate(dot(n,normalize(float3(-.52,.59,-.74))));
                float gloss=pow(saturate(dot(n,normalize(float3(-.46,.11,-1)))),72);
                float edge=pow(1-saturate(abs(n.z)),3)*saturate(n.y+.66);
                return half4(base*(.29+.84*diffuse)+half3(.64,.89,1)*(.14*gloss+.24*edge),1);
            }
            ENDHLSL
        }
    }
}
