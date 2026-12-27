Shader "Horora/AgedPaint" {
 Properties {
    _BaseMap("Finish",2D)="white"{}
    _Weather("Weathering",2D)="white"{}
    _BaseColor("Tint",Color)=(1,1,1,1)
    _Kind("Surface",Float)=0
    [HideInInspector] _StallPaint("Cubicle numeral",2D)="black"{}
    [HideInInspector] _PaintedStall("Hand painted",Float)=0
    [Toggle(_CLINIC_FITTINGS)] _Fittings("Clinic hardware", Float)=0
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
        #pragma shader_feature_local_fragment _CLINIC_FITTINGS
        #if defined(_CLINIC_FITTINGS)
            #define _SPECULAR_COLOR 1
        #endif
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
        TEXTURE2D(_StallPaint); SAMPLER(sampler_StallPaint);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _BaseMap_ST;
        float _Kind, _PaintedStall;
        float4x4 _LeafToPaint;
        CBUFFER_END
        struct V {float4 cs:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float fog:TEXCOORD3;half4 tint:TEXCOORD4;};
        V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 paint:COLOR){
            V o;o.tint=paint;o.pos=TransformObjectToWorld(p.xyz);o.cs=TransformWorldToHClip(o.pos);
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
            if(_Kind>4.5){
                // Faded enamel lettering stays legible even in the deepest wear spots.
                half wear=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*6).g;
                base=lerp(half3(.64,.57,.45),half3(.88,.84,.76),smoothstep(.22,.77,wear));
            }else if(_Kind>3.5){
                base*=i.tint.rgb;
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
            if(_PaintedStall>.5){
                float3 p=mul(_LeafToPaint,float4(TransformWorldToObject(i.pos),1)).xyz;
                float2 uv=p.xy+.5;
                half coverage=SAMPLE_TEXTURE2D(_StallPaint,sampler_StallPaint,saturate(uv)).r;
                // Keep the reverse face clean. Let the original enamel show through worn strokes.
                half wear=saturate(dot(s.albedo,half3(.6,1.6,.5)));
                half3 pigment=half3(.72,.57,.37)*(.80h+.48h*wear);
                s.albedo=lerp(s.albedo,pigment,coverage*.94h*step(p.z,0)*step(max(abs(p.x),abs(p.y)),.5));
            }
            #if defined(_CLINIC_FITTINGS)
            // Alpha 1 preserves the painted panel. Hardware carries its own finish
            // and local wear coordinates so the grain follows the swinging leaf.
            if(i.tint.a<.99h){
                half wear=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*.17).g;
                half grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*float2(.4,4)).g;
                half sheen=i.tint.a;
                s.albedo=i.tint.rgb*(.79h+.29h*wear+.11h*grain);
                s.smoothness=saturate(sheen+.1h*(grain-.5h));
                s.specular=.52h*sheen*sheen;
                // Broad reflection of the ceiling on brushed metal, lit with the prop.
                half sky=reflect(-d.viewDirectionWS,d.normalWS).y;
                half strip=1.h-smoothstep(.04h,.33h,abs(sky-.48h));
                s.albedo*=lerp(1.h,.69h+.64h*strip+.23h*sky,smoothstep(.38h,.65h,sheen));
                // The screw and cylinder cap UVs are centred at (60,5) and (64,5).
                if(i.uv.x>50){
                    bool lockFace=i.uv.x>62;
                    float2 p=i.uv-float2(lockFace?64:60,5);
                    float slot=max(abs(p.x+.28*p.y)-.068,abs(p.y)-.39);
                    if(lockFace){
                        slot=min(length(p-float2(0,.24))-.24,
                                 max(abs(p.x+.04*p.y)-.13,abs(p.y+.23)-.41));
                    }
                    float aa=max(.01,fwidth(slot));
                    half mask=smoothstep(-aa,aa,slot);
                    s.albedo*=lerp(.06h,1.h,mask);
                    s.specular*=mask;
                }
            }
            #endif
            half4 col=UniversalFragmentBlinnPhong(d,s);
            col.rgb=MixFog(col.rgb,i.fog);return col;
        }
        ENDHLSL
    }
    UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
