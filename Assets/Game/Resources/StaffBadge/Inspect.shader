Shader "Hidden/Horora/StaffBadge" {
    Properties { _MainTex ("Print",2D)="white"{} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Laminate
            sampler2D _MainTex;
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
                return half4(ink*(.52+.48*diffuse)+half3(.15,.17,.18)*glint,1);
            }
            ENDHLSL
        }
    }
}
