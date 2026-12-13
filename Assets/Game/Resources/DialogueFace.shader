Shader "Horora/DialogueFace" {
    Properties {
        [MainTexture] _BaseMap("Portrait atlas",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _Mood("Brow, eyes, mouth opening, frown",Vector)=(0,0,0,0)
        _Cull("Cull",Float)=0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Art/Rodin/HororaFade.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _Mood, _BrowAxis;
            CBUFFER_END
            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float fog:TEXCOORD1;
            };
            static const float2 atlas=float2(992,1586);
            Varyings Vert(float3 vertex:POSITION,float2 uv:TEXCOORD0){
                float3 world=TransformObjectToWorld(vertex);
                float2 texel=float2(uv.x,1-uv.y)*atlas;
                // The rig's two separate brow strips share a swatch at y=380.
                if(abs(texel.y-380)<1 && texel.x<70){
                    float u=saturate((texel.x-13)/53);
                    float lift=_Mood.x*(.016-.026*u)+max(_Mood.y,0)*.010;
                    world+=_BrowAxis.xyz*lift;
                }
                Varyings o;
                o.pos=TransformWorldToHClip(world);
                o.fog=ComputeFogFactor(o.pos.z);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                ClipHorora(i.pos);
                // Coordinates relative to the bridge of the nose on the face island.
                float2 p=float2(i.uv.x,1-i.uv.y)*atlas-float2(496,214);
                float x=abs(p.x);
                float eye=(1-smoothstep(20,34,abs(p.y)))*smoothstep(10,24,x)*(1-smoothstep(76,95,x));
                float2 uv=i.uv;
                float upper=1-smoothstep(-7,12,p.y);
                float lift=_Mood.y*(upper*6-1)+_Mood.x*clamp((48-x)*.21,-6,6)*upper;
                uv.y-=eye*lift/atlas.y;
                float erase=(1-smoothstep(17,24,x))*(1-smoothstep(7,12,abs(p.y-60)));
                // Sample the cheek beside the painted smile, preserving the skin gradient.
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half3 skin=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(520/atlas.x,i.uv.y)).rgb;
                c=lerp(c,skin,erase);
                float open=_Mood.z;
                float width=14+open*(5-9*max(_Mood.y,0));
                float u=p.x/width;
                float arc=60+_Mood.w*(min(u*u,1)*5-1.5);
                float2 lip=float2(u,(p.y-arc)/(1.28+open*10));
                float dist=length(lip);
                float aa=clamp(fwidth(dist)*.54,.055,.86);
                float coverage=1-smoothstep(1-aa,1+aa,dist);
                half3 ink=half3(.128,.013,.021);
                half3 tongue=lerp(half3(.16,.012,.023),half3(.72,.15,.18),smoothstep(.04,.66,lip.y+.29*u*u));
                float teeth=smoothstep(.47,.78,-lip.y)*smoothstep(.5,.86,open);
                half3 inside=lerp(tongue,half3(.98,.81,.74),teeth);
                c=lerp(c,lerp(ink,inside,(1-smoothstep(.72,.94,dist))*saturate(open*4)),coverage);
                return half4(MixFog(c*_BaseColor.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Horora/Character/DepthOnly"
        UsePass "Horora/Character/DepthNormalsOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
