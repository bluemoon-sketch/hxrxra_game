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
        struct V {float4 cs:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float fog:TEXCOORD3;};
        V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
            V o;o.pos=TransformObjectToWorld(p.xyz);o.cs=TransformWorldToHClip(o.pos);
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
            if(_Kind>2.5){
                // Preserve the original enamel and exposed metal rim. Rain leaves
                // more residue along the folded edge than across the lettering.
                float2 xy=i.pos.xy;
                float rim=smoothstep(.39,.66,abs(xy.y-3.34));
                float runoff=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,xy*float2(.72,.34)).g;
                float grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,xy*float2(2.3,1.2)).g;
                float stain=1-smoothstep(.12,.56,runoff*.7+grain*.3);
                base*=.94+.25*grain;
                base=lerp(base,half3(.16,.072,.035),stain*(.17+.63*rim));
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
                    clip(chips-.096);
                    base=lerp(half3(.106,.063,.04),half3(.77,.74,.68),chips)*(.64+b*.61);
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
