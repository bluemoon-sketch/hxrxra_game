Shader "Horora/Silver" {
 Properties {
    _Reflection("Reflection", 2D)="black"{}
    _Bounds("Window",Vector)=(0,0,1,1)
    _BaseMap("Tarnish",2D)="white"{}
 }
 SubShader {
    Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
    Pass {
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Reflection); SAMPLER(sampler_Reflection);
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _Bounds;
        CBUFFER_END
        struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
        Varyings vert(float4 p:POSITION){
            Varyings o;
            float3 world=TransformObjectToWorld(p.xyz);
            o.position=TransformWorldToHClip(world);
            o.uv=(world.xy-_Bounds.xy)/_Bounds.zw;
            return o;
        }
        half4 frag(Varyings i):SV_Target{
            float2 edge=float2(abs(abs(i.uv.x-.5)-.291)*4.76,abs(i.uv.y-.5)*2);
            half dirt=1-SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*float2(2,1)).g;
            half stain=saturate(dirt*(.18+1.26*smoothstep(.8,1,max(edge.x,edge.y))));
            half3 rgb=SAMPLE_TEXTURE2D(_Reflection,sampler_Reflection,i.uv).rgb;
            return half4(lerp(rgb*half3(.88,.95,.96),half3(.12,.145,.14),stain),1);
        }
        ENDHLSL
    }
 }
}
