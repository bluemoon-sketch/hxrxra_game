Shader "Hidden/Horora/WardSkin" {
    Properties {
        [MainTexture] _BaseMap("Skin",2D)="white"{}
        [MainColor] _BaseColor("Tint", Color)=(1,1,1,1)
        [Normal] _BumpMap("Normal Map", 2D)="bump"{}
        _BumpScale("Normal Strength", Float)=1
        _DetailMask("Detail Mask", 2D)="white"{}
        _DetailAlbedoMap("Detail Albedo", 2D)="linearGrey"{}
        [Normal] _DetailNormalMap("Detail Normal", 2D)="bump"{}
        _DetailNormalMapScale("Detail Normal Strength", Float)=1
        _EmissionMap("Emission",2D)="white"{}
        _EmissionColor("Emission",Color)=(0,0,0,1)
        _Smoothness("Smoothness", Float)=.185
        _Metallic("Metallic", Float)=0
        _Cull("Cull", Float)=0
        [HideInInspector] _WardFade("Retreat fade", Range(0,1))=0
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Cull [_Cull]
        HLSLINCLUDE
        #include "WardClip.hlsl"
        #include "OxygenBurn.hlsl"
        ENDHLSL
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment SkinFragment
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local _ _DETAIL_MULX2
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _EMISSION 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            float4 _WardHit;
            float4 _DrainPulse;
            half4 SkinFragment(Varyings i):SV_Target {
                WardClip(i.positionWS);
                float edge=1;
                if(_BurnAge>0)edge=BurnMask(TransformWorldToObject(i.positionWS));
                half4 color;
                LitPassFragment(i, color);
                if(_DrainPulse.w>0){
                    float3 diff=i.positionWS-_DrainPulse.xyz;
                    float flow=_DrainPulse.w*(1-smoothstep(.002,.016,dot(diff,diff)));
                    color.rgb=lerp(color.rgb,color.rgb*half3(.65,.06,.035)+half3(.067,.001,.001),flow);
                }
                float remaining=_WardHit.w-_Time.y;
                if(remaining>0){
                    float heat=saturate(remaining*7.4);
                    float3 offset=i.positionWS-_WardHit.xyz;
                    float spot=exp2(-6.4*dot(offset,offset));
                    float rim=1-saturate(dot(normalize(i.normalWS),GetWorldSpaceNormalizeViewDir(i.positionWS)));
                    color.rgb+=heat*heat*(half3(.91,.047,.015)*(spot+.053*rim*rim)
                        +half3(1,.55,.22)*spot*spot*heat);
                }
                if(_BurnAge>0){
                    // Scorch, brittle charcoal and finally a thin, uneven incandescent rim.
                    float3 p=TransformWorldToObject(i.positionWS);
                    float fleck=BurnNoise(p*74);
                    float heat=1-smoothstep(0,.034+.032*fleck,edge);
                    float soot=1-smoothstep(.042,.165,edge);
                    color.rgb*=lerp(1,.08+.12*fleck,soot);
                    color.rgb+=soot*half3(.018,.009,.006)*fleck;
                    color.rgb+=heat*(.18+fleck)*lerp(half3(.48,.042,.004),half3(2.8,.82,.12),heat*heat);
                }
                return color;
            }
            ENDHLSL
        }
        Pass {
            Tags {"LightMode"="ShadowCaster"}
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Mask
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            struct ShadowData {float4 cs:SV_POSITION; float3 ws:TEXCOORD0;};
            ShadowData Cast(Attributes a) {
                ShadowData v;
                v.cs=GetShadowPositionHClip(a);
                v.ws=TransformObjectToWorld(a.positionOS.xyz);
                return v;
            }
            half4 Mask(ShadowData i):SV_Target {WardClip(i.ws);if(_BurnAge>0)BurnMask(TransformWorldToObject(i.ws));return 0;}
            ENDHLSL
        }
        Pass {
            Tags {"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct DepthData {float4 cs:SV_POSITION; float3 ws:TEXCOORD0;};
            DepthData DepthVert(float3 p:POSITION) {
                DepthData v;
                v.ws=TransformObjectToWorld(p);
                v.cs=TransformWorldToHClip(v.ws);
                return v;
            }
            float DepthFrag(DepthData i):SV_Target {WardClip(i.ws);if(_BurnAge>0)BurnMask(TransformWorldToObject(i.ws));return i.cs.z;}
            ENDHLSL
        }
    }
}
