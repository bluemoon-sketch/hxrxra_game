Shader "Horora/MirrorGrin" {
    Properties {
        [MainTexture] _BaseMap("Face",2D)="white"{}
        [NoScaleOffset] _FaceMap("Face light thresholds",2D)="black"{}
        [NoScaleOffset] _ActorLUT("Actor lighting",2D)="white"{}
        _BaseColor("Room tint",Color)=(.1,.12,.18,1)
        _Grin("Smile",Range(0,1))=0
        _Tears("Tears",Range(0,1))=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="Unlit" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4x4 _WorldToHead;
            float _Grin,_Tears;
            CBUFFER_END
            float3 MirrorWorld(float3 p, out float lift) {
                // Round the chin only on the reflected face. Fade before the neck seam and lower lip.
                float3 world=TransformObjectToWorld(p.xyz);
                float3 jaw=mul(_WorldToHead,float4(world,1)).xyz;
                float arc=-.0063+6.5*jaw.x*jaw.x;
                float weight=smoothstep(.047,.057,abs(jaw.z))*(1-smoothstep(.032,.048,abs(jaw.x)));
                weight*=1-smoothstep(0,.007,jaw.y-arc);
                lift=(arc-jaw.y)*weight*.94*smoothstep(0,.52,_Grin);
                return world+_WorldToHead[1].xyz*lift;
            }
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define _PORTRAIT 1
            #include "../Art/Rodin/HororaSurface.hlsl"
            struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float2 edge:TEXCOORD1; float3 world:TEXCOORD2; half3 paint:TEXCOORD3; half fog:TEXCOORD4; };
            V vert(float4 p:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0,half4 paint:COLOR){
                float lift;
                float3 world=MirrorWorld(p.xyz,lift);
                // Keep the original planar face projection locked to the mouth.
                uv.y+=lift*(973.0/1586.0);
                V o;o.position=TransformWorldToHClip(world);o.uv=uv;
                o.world=world;
                o.edge=float2(dot(TransformObjectToWorldNormal(normal),GetWorldSpaceNormalizeViewDir(world)),1-paint.a);
                o.paint=half3(paint.rg,1-paint.b);
                o.fog=ComputeFogFactor(o.position.z);
                return o;
            }
            float disk(float2 d,float r){return 1-smoothstep(r-.6,r+.6,length(d));}
            half4 frag(V i):SV_Target{
                // The Twins_Body face patch is projected in the front design's pixel space.
                float2 p=PortraitPixels(i.uv);
                float a=abs(p.x);
                float s=_Grin;
                float3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half cool=1-smoothstep(.14,.67,_BaseColor.g);
                half3 lit=tex*PortraitHairTint(i.edge);
                float3 color=ApplyCrown(lit,tex,i.paint,cool)*PortraitExposure(_BaseColor.rgb);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    half ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.position)).directAmbientOcclusion;
                    color*=ao;
                #endif
                half fog=InitializeInputDataFog(float4(i.world,1),i.fog);
                color=MixFog(color,fog);
                if (IsFringe(i.uv)) return half4(color,1);
                float mask=1-smoothstep(.64,1.05,length((p-float2(0,26))/float2(87,81)));
                float3 cold=color*float3(.94,.92,.99);
                float2 eye=float2(a-47,p.y-2);
                float hollow=length(eye/float2(32,23));
                cold*=.16+.84*smoothstep(.42,1.36,hollow);
                float pupil=disk(eye+float2(1,0),5.6-2.6*s);
                cold+=float3(.95,.034,.012)*pupil+float3(1,.7,.56)*disk(eye+float2(1.8,1),1.14);
                color=lerp(color,cold,mask*s);
                // The corners lift first, followed by an uneven sliver of enamel.
                float u=p.x/(17+33*s);
                float arc=60-(5+18*s)*u*u+1.9*u;
                float h=pow(saturate(1-u*u),.69);
                float lip=p.y-arc;
                float edge=abs(lip-2*h*s)-(1.15+(10+1.4*sin(u*4))*s*h);
                float mouth=(1-smoothstep(-.45,.65,edge))*(1-smoothstep(.98,1.05,abs(u)));
                float3 red=float3(.16,.006,.011);
                float dent=abs(frac((p.x+sin(p.x*.15))* .128)-.5);
                float glint=1-smoothstep(.02,.11,dent);
                float teeth=smoothstep(-8*h*s-1,-8*h*s+.7,lip)*(1-smoothstep(-.4,.8,lip+h*(1.8+glint*1.4)));
                float3 smile=lerp(float3(.009,.001,.003),float3(.66,.55,.46)*(.95-.32*glint)*h,teeth);
                smile=lerp(smile,red,smoothstep(-2,0,edge));
                color=lerp(color,smile,mouth*smoothstep(0,.38,s));
                // Separate rivulets grow out of each lower lid, pooling at their leading edge.
                float side=step(0,p.x);
                float y=p.y-16;
                float end=lerp(56,63,side)*saturate((_Tears-side*.09)*1.12);
                float drift=sin(y*.18+side)*1.2+sin(y*.41)*.47;
                float x=a-46+drift+y*(.11+side*.035);
                float breadth=2.6+.58*sin(y*.27)+3.8*exp(-abs(y)*.17);
                float flow=smoothstep(-3,2,y)*(1-smoothstep(end-.6,end+.6,y));
                float drop=disk(float2(x,(y-end)*.78),3.4);
                float spill=max(drop,flow*(1-smoothstep(breadth-.52,breadth+.61,abs(x))));
                float shine=flow*(1-smoothstep(.1,.95,abs(x+1.3)))*(.44+.37*sin(y*.5));
                shine+=disk(float2(x+1.1,y-end-1),.95);
                float3 blood=float3(.28,.002,.008)+float3(.37,.018,.014)*saturate(.42+x*.28)+shine*float3(.74,.36,.31);
                color=lerp(color,blood,spill*smoothstep(0,.06,_Tears));
                return half4(color,1);
            }
            ENDHLSL
        }
        // Keep the same occlusion as the player when the mirror swaps materials.
        // Both prepasses must also follow the reflected chin as the smile grows.
        Pass {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex MirrorDepth
            #pragma fragment Depth
            float4 MirrorDepth(float3 p:POSITION):SV_POSITION {
                float lift;
                return TransformWorldToHClip(MirrorWorld(p,lift));
            }
            half Depth(float4 p:SV_POSITION):SV_Target { return p.z; }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex MirrorNormals
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitDepthNormalsPass.hlsl"
            Varyings MirrorNormals(Attributes input) {
                Varyings o=DepthNormalsVertex(input);
                float lift;
                o.positionCS=TransformWorldToHClip(MirrorWorld(input.positionOS.xyz,lift));
                return o;
            }
            ENDHLSL
        }
    }
}
