Shader "Horora/WallClock" {
    Properties {
        [MainTexture] _BaseMap("Casing palette",2D)="white" {}
        [NoScaleOffset] _Dial("Clock face",2D)="white" {}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _Smoothness("Smoothness",Range(0,1))=.29
        _Metallic("Metallic",Range(0,1))=.08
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
            TEXTURE2D(_Dial);
            SAMPLER(sampler_Dial);
            float3 _HospitalClockTurns;

            // Clockwise from twelve. Integrate the thin second hand over a pixel at a distance.
            float HandMask(float2 p,float turns,float tail,float tip,float width,float pixel) {
                float2 axis;
                sincos(turns*TWO_PI,axis.x,axis.y);
                float along=dot(p,axis);
                float across=abs(dot(p,float2(axis.y,-axis.x)));
                float coverage=saturate((width-across)/pixel+.5)-saturate((-width-across)/pixel+.5);
                return coverage*saturate(min(along+tail,tip-along)/pixel+.5);
            }

            void ClockSurface(float2 uv,out SurfaceData surface) {
                InitializeStandardLitSurfaceData(uv,surface);
                // Both imported clocks put the dial in this atlas cell. Preserve the metal rim.
                float2 face=uv*4-float2(3,1);
                if(any(face<0)||any(face>1))return;
                float2 p=(face-.5)*512;
                float pixel=max(.5,max(length(ddx(p)),length(ddy(p))));
                half3 paper=SAMPLE_TEXTURE2D(_Dial,sampler_Dial,face).rgb;
                float hour=HandMask(p,_HospitalClockTurns.x,0,122,8,pixel);
                float minute=HandMask(p,_HospitalClockTurns.y,0,190,5.5,pixel);
                float second=HandMask(p,_HospitalClockTurns.z,62,205,2.2,pixel);
                half3 ink=half3(.030,.060,.063);
                half3 color=lerp(paper,ink,max(hour,minute));
                color=lerp(color,half3(.43,.038,.021),second);
                float r=length(p);
                color=lerp(color,ink,saturate((19-r)/pixel+.5));
                surface.albedo=lerp(color,half3(.35,.21,.092),saturate((10-r)/pixel+.5));
            }
            #define InitializeStandardLitSurfaceData ClockSurface
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
