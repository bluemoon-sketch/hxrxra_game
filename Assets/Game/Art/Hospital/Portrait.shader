Shader "Horora/Portrait" {
 Properties {
   [PerRendererData] _MainTex("Faces",2D)="white"{}
   [HideInInspector] _MapGUI("Map GUI", Float)=0
 }
 SubShader {
   Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
   Cull Off ZTest [unity_GUIZTestMode] ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   Pass {
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
    half _MapGUI;
    struct V {float4 cs:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
    V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
        V o;o.cs=TransformObjectToHClip(p.xyz);o.uv=uv;o.color=color;return o;
    }
    half4 frag(V i):SV_Target{
        float2 cell=floor(i.uv*2);
        float2 baseUV=frac(i.uv*2)*.5+float2(0,.5);
        float2 xy=float2(baseUV.x,1-baseUV.y)*1254;
        float2 offset=float2(cell.x*(618+cell.y),-(1-cell.y)*628)/1254;
        half4 body=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,baseUV);
        half4 face=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,baseUV+offset);
        float mask=1-smoothstep(.88,1,length((xy-float2(397,202))/float2(100,100)));
        half4 portrait=lerp(body,face,mask);
        // The map's IMGUI target expects display RGB. Canvas handles conversion itself.
        #ifndef UNITY_COLORSPACE_GAMMA
        if (_MapGUI > .5h) portrait.rgb=LinearToSRGB(portrait.rgb);
        #endif
        return portrait*i.color;
    }
    ENDHLSL
   }
 }
}
