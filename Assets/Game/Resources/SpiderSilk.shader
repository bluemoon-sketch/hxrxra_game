Shader "Hidden/Horora/SpiderSilk" {
    Properties {
        [HideInInspector] _Dust ("Settled silk", Float)=0
        [HideInInspector] _Burn ("Ash", Float)=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Dust, _Burn;
            CBUFFER_END
            struct Input {float3 pos:POSITION;float3 axis:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct Output {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float edge:TEXCOORD1;float4 color:COLOR;};
            Output Vert(Input i){
                Output o;
                float3 v=GetCameraPositionWS()-i.pos;
                float3 side=normalize(cross(i.axis,v)+float3(1e-6,0,0));
                float pixel=length(v)*2/(_ScreenParams.y*abs(UNITY_MATRIX_P[1][1]));
                float width=max(i.uv.y,pixel*.84);
                o.pos=TransformWorldToHClip(i.pos+side*i.uv.x*width);
                o.edge=i.uv.x;
                o.world=i.pos;
                o.color=i.color;
                o.color.a*=saturate(1.65*i.uv.y/width);
                return o;
            }
            half4 Frag(Output i):SV_Target{
                float f=dot(i.world,float3(7.1,15.7,9.3));
                float h=sin(f*5+sin(f*2.7)*2.2);
                float dew=pow(saturate(h),18);
                float spec=pow(saturate(sin(f*.92+_Time.y*.86)),7);
                float center=1-abs(i.edge);
                float alpha=saturate(center*(1.3+dew*2))*(.77+.2*h+.2*spec);
                if(_Dust>0){
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                    half3 radiance=0;
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        radiance+=lamp.color*lamp.distanceAttenuation*lamp.shadowAttenuation;
                    LIGHT_LOOP_END
                    half3 light=radiance/(.62+ radiance);
                    half3 fiber=half3(.68,.66,.56)*(.052+light*(.49+.16*dew+.06*h));
                    alpha=smoothstep(0,.85,center)*(.78+.15*h+.16*dew);
                    if(_Dust>1)fiber+=half3(.041,.045,.039);
                    if(_Burn>0){
                        float bite=.38+.17*sin(f*.25)+.16*sin(dot(i.world,float3(2,14,6)))+.12*h;
                        alpha*=smoothstep(-.14,0,bite-_Burn);
                        fiber=lerp(fiber,half3(.11,.086,.061),smoothstep(-.2,.03,_Burn-bite));
                    }
                    return half4(fiber,alpha*i.color.a);
                }
                return half4(i.color.rgb*(.55+.4*spec+dew*.67+center*.29),alpha*i.color.a);
            }
            ENDHLSL
        }
    }
}
