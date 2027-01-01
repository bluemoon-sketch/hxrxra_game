Shader "Horora/BedroomNight" {
    Properties {
        [MainTexture] _BaseMap("Night panorama", 2D) = "black" {}
        [MainColor] _BaseColor("Tint",Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 pane : TEXCOORD1;
            };
            Varyings vert(float3 position : POSITION,float2 uv : TEXCOORD0) {
                Varyings o;
                o.world=TransformObjectToWorld(position);
                o.position=TransformWorldToHClip(o.world);
                o.pane=float2(-uv.x,uv.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target {
                // Both panes use metres from the same centre, including the sash gap.
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float2 uv=float2(.338,.50)+i.pane*float2(.52,.76)+float2(view.z,-view.y)*float2(.057,.093);
                half3 sky=SAMPLE_TEXTURE2D_BIAS(_BaseMap,sampler_BaseMap,uv,.06).rgb*_BaseColor.rgb;
                half rim=1-smoothstep(0,.06,min(.53-abs(i.pane.x),.52-abs(i.pane.y)));
                half angle=1-abs(view.x);
                half3 haze=half3(.012,.016,.036)*(.42+angle);
                return half4(sky*(1-.26*rim)+haze,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
}
