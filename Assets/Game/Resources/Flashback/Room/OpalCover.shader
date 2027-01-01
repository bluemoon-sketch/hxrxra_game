Shader "Horora/OpalCover" {
    Properties {
        [MainColor][HDR] _BaseColor("Diffused light", Color) = (1.10,1.01,.89,1)
        _Frost("Frost", Range(0,0.12)) = 0.045
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Frost;
            CBUFFER_END

            struct Varyings {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings vert(float3 position : POSITION, float3 normal : NORMAL) {
                Varyings o;
                o.world=TransformObjectToWorld(position);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                return o;
            }

            // A fine moulded grain, filtered out before it can shimmer at a distance.
            float grain(float2 p) {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 h=dot(cell,float2(.1031,.1799))+float4(0,.1031,.1799,.283);
                h=frac(h);
                h=frac(h*(h+31.32)*19.19);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y)-.5;
            }
            half4 frag(Varyings i) : SV_Target {
                float3 p=i.world-TransformObjectToWorld(float3(0,0,0));
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half facing=saturate(dot(n,v));

                // The lens is 552 mm wide with a recessed border around the central panel.
                float2 corner=abs(p.xz)-.209;
                float edge=length(max(corner,0))+min(max(corner.x,corner.y),0)+.209;
                half border=smoothstep(.17,.25,edge);
                half recess=1-smoothstep(.001,.008,abs(edge-.243));
                half seat=1-smoothstep(.031,.061,-p.y);
                half transmission=1-.115h*border-.105h*recess-.26h*seat;
                transmission*=1-.105h*saturate(dot(p.xz,p.xz)*10);
                half3 color=_BaseColor.rgb*transmission;
                color*=lerp(half3(.94,.874,.81),half3(1,1,1),facing);
                float2 uv=p.xz*560;
                float fade=1-smoothstep(.55,1.8,max(length(ddx(uv)),length(ddy(uv))));
                color*=1+_Frost*grain(uv)*fade;

                half3 reflected=reflect(-v,n);
                half sheen=pow(saturate(dot(reflected,normalize(half3(.75,-.48,.44)))),14);
                color+=half3(.80,.89,1)*(.10h*sheen+.145h*pow(1-facing,3));
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
}
