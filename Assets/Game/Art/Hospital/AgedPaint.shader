Shader "Horora/AgedPaint" {
 Properties {
    _BaseMap("Finish",2D)="white"{}
    _Weather("Weathering",2D)="white"{}
    _BaseColor("Tint",Color)=(1,1,1,1)
    _Kind("Surface",Float)=0
    _Cull("Cull",Float)=0
    _Cutoff("Cutoff",Float)=0
 }
 SubShader {
    Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
    Pass {
        Tags {"LightMode"="UniversalForwardOnly"}
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma target 3.5
        #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
        #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
        #pragma multi_compile_fog
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _BaseMap_ST;
        float _Kind;
        CBUFFER_END
        struct V {float4 cs:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float fog:TEXCOORD3;half3 tint:TEXCOORD4;};
        V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 paint:COLOR){
            V o;o.tint=paint.rgb;o.pos=TransformObjectToWorld(p.xyz);o.cs=TransformWorldToHClip(o.pos);
            o.n=TransformObjectToWorldNormal(n);o.uv=TRANSFORM_TEX(uv,_BaseMap);o.fog=ComputeFogFactor(o.cs.z);return o;
        }
        half4 frag(V i):SV_Target{
            InputData d=(InputData)0;
            d.positionWS=i.pos;d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.pos);
            d.normalWS=normalize(i.n)* (dot(i.n,d.viewDirectionWS)<0?-1:1);
            d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.cs);
            d.bakedGI=SampleSH(d.normalWS);d.shadowMask=1;
            float2 wall=float2(abs(i.n.x)>.7?i.pos.z:i.pos.x,i.pos.y);
            half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
            if(_Kind>3.5){
                base*=i.tint;
            }else if(_Kind>2.5){
                // Marquee.fbx is imported in centimetres with Z up. Keep the Rodin
                // case on its original UVs. The print is lit by the scene.
                float3 p=TransformWorldToObject(i.pos)*100;
                // Reserve unprinted margins beside the street lamps.
                float2 q=float2(p.x/8.17, p.z/1.39-.5);
                float rim=smoothstep(.41,.5,abs(q.x));
                float2 uv=.5+q*float2(1.075-.075*rim,.78+1.46*q.y*q.y);
                half3 print=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,saturate(uv)).rgb;
                half face=smoothstep(.055,.072,p.y)*(1-smoothstep(.087,.118,p.y));
                face*=smoothstep(.35,.88,-i.n.z);
                base=lerp(base*.54,print,face);
            }else if(_Kind<.5){
                float u=wall.x*.307+abs(i.n.x) * .41;
                float k=floor(u);
                float2 cell=float2(frac(k*.5),frac(floor(k*.5)*.5));
                float2 local=float2(frac(u),saturate(wall.y/3.68));
                float2 uv=cell+.012+local*.476;
                half3 wear=SAMPLE_TEXTURE2D_GRAD(_Weather,sampler_Weather,uv,ddx(wall)*.14,ddy(wall)*.14).rgb;
                float blend=smoothstep(0,.102,min(local.x,1-local.x));
                base=lerp(.62,wear*1.16,blend)*(.73+.42*base);
            }else{
                float2 uv=wall*(_Kind>1.5?float2(2.53,2.11):float2(.47,.38));
                float a=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv).g;
                float b=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv*float2(3.5,1.27)+.23).g;
                float chips=smoothstep(.21,.49,a*.64+b*.36);
                if(_Kind>1.5){
                    float mottling=smoothstep(.35,.56,a*.6+b*.4);
                    base=lerp(half3(.093,.051,.029),half3(.74,.695,.59),mottling)*(.51+b*.78);
                }else{
                    float wet=1-smoothstep(.05,.72,i.pos.y);
                    base*=lerp(float3(.19,.12,.08),1, chips)*(.59+.68*a)*(1-wet*.36);
                }
            }
            SurfaceData s=(SurfaceData)0;s.albedo=base*_BaseColor.rgb;s.alpha=1;s.occlusion=1;
            half4 col=UniversalFragmentBlinnPhong(d,s);
            col.rgb=MixFog(col.rgb,i.fog);return col;
        }
        ENDHLSL
    }
    UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
