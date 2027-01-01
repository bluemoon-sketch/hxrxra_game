Shader "Horora/Portrait" {
 Properties {
   [PerRendererData] _MainTex("Faces",2D)="white"{}
   [HideInInspector] _Expression("Expression",2D)="white"{}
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
    TEXTURE2D(_Expression);SAMPLER(sampler_Expression);
    half _MapGUI;
    struct V {float4 cs:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
    V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
        V o;o.cs=TransformObjectToHClip(p.xyz);o.uv=uv;o.color=color;return o;
    }
    half4 frag(V i):SV_Target{
        // SheetUV encodes the expression in a virtual 4 x 2 grid.
        float2 grid=i.uv*float2(4,2);
        float2 uv=frac(grid);
        float column=floor(grid.x);
        // The left 3/4 of the atlas is the fixed 1254px portrait. Three
        // 418px expression tiles run down its right edge, starting with Laugh.
        half4 portrait=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv*float2(.75,1));
        float2 delta=uv*1254-float2(780,854);
        float2 d=abs(delta);
        float mask=1-smoothstep(174,200,max(d.x,d.y));
        if(grid.y<1){
            half4 face=SAMPLE_TEXTURE2D(_Expression,sampler_Expression,uv);
            portrait=lerp(portrait,face,mask);
        }else if(column>0){
            float2 tile=float2(1254+209,(3-column)*418+209);
            half4 face=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,(tile+delta)/float2(1672,1254));
            portrait=lerp(portrait,face,mask);
        }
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
