Shader "Horora/Luminol" {
    Properties {
        _Mark1 ("1", 2D) = "black" {}
        _Mark2 ("2", 2D) = "black" {}
        _Mark3 ("3", 2D) = "black" {}
        _Mark4 ("4", 2D) = "black" {}
        _Mark5 ("5", 2D) = "black" {}
        _Mark6 ("6", 2D) = "black" {}
        _Mark7 ("7", 2D) = "black" {}
        _Mark8 ("8", 2D) = "black" {}
        _Mark9 ("9", 2D) = "black" {}
        _MarkNumbers ("Numbers", 2D) = "black" {}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Torch;
            CBUFFER_END
            SAMPLER(sampler_Mark1);
            TEXTURE2D(_Mark1);
            TEXTURE2D(_Mark2);
            TEXTURE2D(_Mark3);
            TEXTURE2D(_Mark4);
            TEXTURE2D(_Mark5);
            TEXTURE2D(_Mark6);
            TEXTURE2D(_Mark7);
            TEXTURE2D(_Mark8);
            TEXTURE2D(_Mark9);
            TEXTURE2D(_MarkNumbers);
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; };
            Varyings Vert(float3 pos:POSITION, float2 uv:TEXCOORD0){
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=uv;
                return o;
            }

            // Use the player's own spot attenuation and shadow map, including penumbra.
            float Exposure(Varyings i){
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                float exposure=0;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    #if USE_CLUSTER_LIGHT_LOOP
                        uint index=lightIndex;
                    #else
                        uint index=GetPerObjectLightIndex(lightIndex);
                    #endif
                    #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                        float3 source=_AdditionalLightsBuffer[index].position.xyz;
                    #else
                        float3 source=_AdditionalLightsPosition[index].xyz;
                    #endif
                    float3 delta=source-_Torch.xyz;
                    if(dot(delta,delta)<0.000001){
                        Light lamp=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        float3 ray=i.world-source;
                        exposure=lamp.distanceAttenuation*dot(ray,ray)*lamp.shadowAttenuation*_Torch.w;
                    }
                LIGHT_LOOP_END
                return smoothstep(.005,.5,exposure);
            }

            // Reuse the door brushwork. A softer mip supplies a thin cyan fringe.
            half2 Ink(TEXTURE2D_PARAM(tex,smp),float2 uv,float lod,float halo){
                return half2(SAMPLE_TEXTURE2D_LOD(tex,smp,uv,lod).a,
                             SAMPLE_TEXTURE2D_LOD(tex,smp,uv,max(lod,halo)).a);
            }
            half2 Symbol(int id,float2 uv,float lod){
                if(id==1)return Ink(TEXTURE2D_ARGS(_Mark1,sampler_Mark1),uv,lod,4);
                if(id==2)return Ink(TEXTURE2D_ARGS(_Mark2,sampler_Mark1),uv,lod,4);
                if(id==3)return Ink(TEXTURE2D_ARGS(_Mark3,sampler_Mark1),uv,lod,4);
                if(id==4)return Ink(TEXTURE2D_ARGS(_Mark4,sampler_Mark1),uv,lod,4);
                if(id==5)return Ink(TEXTURE2D_ARGS(_Mark5,sampler_Mark1),uv,lod,4);
                if(id==6)return Ink(TEXTURE2D_ARGS(_Mark6,sampler_Mark1),uv,lod,4);
                if(id==7)return Ink(TEXTURE2D_ARGS(_Mark7,sampler_Mark1),uv,lod,4);
                if(id==8)return Ink(TEXTURE2D_ARGS(_Mark8,sampler_Mark1),uv,lod,4);
                return Ink(TEXTURE2D_ARGS(_Mark9,sampler_Mark1),uv,lod,4);
            }
            half4 Frag(Varyings i):SV_Target{
                float2 grid=i.uv*3;
                float lod=log2(max(length(ddx(grid)),length(ddy(grid)))*1200);
                float lit=Exposure(i);
                clip(lit-.001);
                float2 tile=floor(grid);
                int id=1+int(tile.x)+3*(2-int(tile.y));
                float2 cell=frac(grid);
                float2 number=(cell-float2(.27,.48+.043*tile.y))*float2(2.30,1.28)+.5;
                float2 mark=(cell-float2(.676,.5))*float2(2.43,1.35)+.5;
                half2 ink=0;
                if(all(abs(number-.5)<.49))
                    ink=Ink(TEXTURE2D_ARGS(_MarkNumbers,sampler_Mark1),(tile+number)/3,lod-.6,5);
                if(all(abs(mark-.5)<.5))
                    ink+=Symbol(id,mark,lod);
                half core=saturate(ink.x*1.18);
                half3 cyan=lerp(half3(.024,.58,1.7),half3(.37,1.52,2.75),core);
                return half4(cyan,lit*saturate(core+ink.y*.66));
            }
            ENDHLSL
        }
    }
}
