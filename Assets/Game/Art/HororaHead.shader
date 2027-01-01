Shader "Horora/Head" {
    Properties {
        [MainTexture] _BaseMap("Tripo",2D)="white"{}
        [MainColor] _BaseColor("Room tint",Color)=(1,1,1,1)
        [HideInInspector] _Cull("Cull",Float)=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="Unlit" }
        Cull Off
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitInput.hlsl"
            #include "Rodin/HororaFade.hlsl"
            #include "ActorToon.hlsl"
            struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 rest:TEXCOORD1; float3 world:TEXCOORD2; half fog:TEXCOORD3; };
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0,float4 rest:TEXCOORD1){
                V o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.uv=uv;
                o.rest=rest;
                o.fog=ComputeFogFactor(o.position.z);
                return o;
            }
            half4 frag(V i):SV_Target{
                ClipHorora(i.position);
                half3 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // Negative UV1.w marks skin beneath the fringe. Lift only the
                // baked rose shadow, leaving the brow line and highlights intact.
                if(i.rest.w<0){
                    half3 skin=max(color,half3(.944,.567,.562));
                    // The last few triangles join skin and hair. Keep the
                    // stretched part skin-coloured right up to the strand.
                    color=lerp(color,skin,smoothstep(.025,.28,-i.rest.w));
                }
                if(i.rest.w>0){
                    half shine=smoothstep(.30,.60,color.g);
                    half3 rose=lerp(half3(1.025,.788,.807),half3(1,.965,.975),shine);
                    // Match the darker rose below the crown highlight. Keep the
                    // correction in bind space so the colour follows the strand.
                    half root=smoothstep(1.23,1.40,i.rest.y)*(1-smoothstep(1.406,1.565,i.rest.y));
                    half3 tint=lerp(half3(.99,.936,.991),half3(.923,.666,.818),root);
                    color*=rose*i.rest.w*lerp(tint,half3(.989,.91,.958),shine);
                }
                half cool=1-smoothstep(.14,.67,_BaseColor.g);
                color=FittedHeadColor(color,i.rest.xyz,cool)*PortraitExposure(_BaseColor.rgb);
                half fog=InitializeInputDataFog(float4(i.world,1),i.fog);
                return half4(MixFog(color,fog),1);
            }
            ENDHLSL
        }
        UsePass "Horora/Character/DepthOnly"
        UsePass "Horora/Character/DepthNormalsOnly"
        UsePass "Horora/Character/ShadowCaster"
    }
}
