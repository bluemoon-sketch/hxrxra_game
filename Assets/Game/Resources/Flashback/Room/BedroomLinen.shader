Shader "Horora/BedroomLinen" {
    Properties {
        [MainColor] _BaseColor("Rose linen",Color) = (1,.84,.82,1)
        [HideInInspector] _BaseMap("Base",2D)="white" {}
        _Smoothness("Smoothness",Range(0,1))=.16
        _Metallic("Metallic",Range(0,1))=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            // Panel coordinates in metres. Fade individual threads below pixel size.
            void Linen(float2 uv,out SurfaceData surface) {
                InitializeStandardLitSurfaceData(uv,surface);
                float aa=max(.0005,fwidth(uv.y)*.6);
                float2 thread=uv*float2(355,415);
                float2 weave=sin(TWO_PI*thread)*(1-smoothstep(.24,.78,fwidth(thread)));
                float band=abs(uv.y-(.575+.18*(abs(uv.x)-.525)));
                half tie=1-smoothstep(.023-aa,.023+aa,band);
                float seam=min(abs(uv.y-.043),abs(uv.y-1.32));
                half edging=1-smoothstep(.006-aa,.006+aa,abs(seam-.013));
                half piping=1-smoothstep(.002-aa,.002+aa,min(seam,abs(band-.017)));
                half3 rose=half3(.71,.405,.485);
                surface.albedo*=1+.036*(weave.x+weave.y);
                surface.albedo*=lerp(half3(1,1,1),rose,max(tie,edging*.53));
                surface.albedo=lerp(surface.albedo,half3(.98,.76,.52),piping*.66);
                surface.emission=surface.albedo*half3(.043,.043,.073);
            }
            #define InitializeStandardLitSurfaceData Linen
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
