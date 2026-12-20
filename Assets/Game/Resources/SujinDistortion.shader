Shader "Hidden/Horora/SujinDistortion" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Distort
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Focus; // eye midpoint, interference, radial blur
            float _Tick;
            float _Wave;
            float _ClearRadius;
            float Hash(float2 p) {
                float3 n=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                n+=dot(n,n.yzx+33.33);
                return frac((n.x+n.y)*n.z);
            }
            half4 SampleScene(float2 uv) {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
            }
            half4 Distort(Varyings input):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                float2 center=_Focus.xy;
                float2 radial=uv-center;
                float radius=length(radial*float2(_ScreenParams.x/_ScreenParams.y,1));
                // Refract the image at the advancing pressure front of the glass strike.
                if(_Wave>0){
                    float d=(radius-_Wave*1.12)/.078;
                    float pulse=exp(-d*d)*saturate(1-_Wave);
                    uv+=radial/max(.05,radius)*(.102*d*pulse);
                }
                half4 color=SampleScene(uv);
                if(_Focus.w>0){
                    // Radial trails with a brief diagonal smear at peak impact.
                    float mask=smoothstep(.05,.34,radius-_ClearRadius)*_Focus.w;
                    float2 drag=float2(.018,-.043)*smoothstep(.72,1,_Focus.w);
                    if(_ClearRadius>0)drag*=mask;
                    float2 stepUV=(radial*(mask*.38)+drag)/20;
                    float jitter=Hash(floor(uv*_ScreenParams.xy));
                    half3 sum=color.rgb;
                    [unroll] for(int i=0;i<20;i++)sum+=SampleScene(uv-stepUV*(i+jitter)).rgb;
                    color.rgb=(sum/21)*(1-.27*mask);
                }else{
                    // Short, broken bands of horizontal tracking noise, never full-screen snow.
                    float band=floor(uv.y*39);
                    float seed=Hash(float2(band,_Tick));
                    float scan=Hash(float2(floor(uv.y*480),_Tick));
                    float block=Hash(float2(floor(uv.x*5+seed),band+_Tick*43));
                    float amount=_Focus.z*smoothstep(.04,.18,radius-_ClearRadius)
                        *saturate(step(.76,seed)*step(.36,block)+.62*step(.967,scan));
                    float2 torn=uv+float2((seed-.88)*.41+(scan-.5)*.013,0);
                    half3 signal=SampleScene(torn).rgb;
                    signal.r=SampleScene(torn+float2(.006,0)).r;
                    signal.b=SampleScene(torn-float2(.006,0)).b;
                    float grain=Hash(floor(uv*_ScreenParams.xy*.6)+_Tick);
                    color.rgb=lerp(color.rgb,signal*.7+pow(grain,4)*.22*half3(.68,.89,1),amount);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
