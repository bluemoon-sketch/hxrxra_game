Shader "Horora/RainGlass" {
 Properties {
    _BaseMap("Mineral film",2D)="white"{}
    _Night("Sky",2D)="black"{}
    _Wet("Exposure to rain",Float)=1
 }
 SubShader {
    Tags {"Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"}
    Pass {
        Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Night); SAMPLER(sampler_Night);
        float _Wet;
        struct V {float4 cs:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;};
        V vert(float4 p:POSITION,float3 n:NORMAL){
            V o;o.p=TransformObjectToWorld(p.xyz);o.cs=TransformWorldToHClip(o.p);o.n=TransformObjectToWorldNormal(n);return o;
        }
        half4 frag(V i):SV_Target{
            float3 v=GetWorldSpaceNormalizeViewDir(i.p);
            float3 n=normalize(i.n);
            float2 uv=float2(abs(n.x)>.6?i.p.z:i.p.x,i.p.y);
            float a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*float2(.818,.52)).g;
            float dirt=saturate((.52-a)*2.25);
            float w=_Wet+step(i.p.z,0);
            float drip=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*float2(6,.36)+float2(0,_Time.y*.023)).g;
            float3 ray=reflect(-v,normalize(n+float3(.024*w*(.6-drip),.022*dirt,0)));
            float2 sky=float2(atan2(ray.z,ray.x)*.159155+.5,.5+asin(ray.y)*.31831);
            float3 light=SAMPLE_TEXTURE2D(_Night,sampler_Night,sky).rgb;
            float edge=pow(1-saturate(dot(v,n)),3);
            float scatter=dirt*.17+w*max(.42-drip,0)*.39;
            return half4(.24*light+float3(.021,.042,.054)*(.52+edge+scatter*4),saturate(.115+.57*edge+scatter));
        }
        ENDHLSL
    }
 }
}
