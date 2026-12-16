Shader "Horora/Sujin Apparition" {
    Properties {
        [MainTexture] _BaseMap ("Rodin Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Surface", 2D) = "bump" {}
        _Visibility ("Visibility", Range(0,1)) = 1
        _Glow ("Cold rim", Range(0,2)) = .37
        _FloorY ("Floor elevation", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
              float _Visibility, _Glow, _FloorY;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 uv : TEXCOORD4;
                float4 tangent : TEXCOORD5;
                float fog : TEXCOORD2;
                float height : TEXCOORD3;
                float4 portrait : TEXCOORD6;
            };
            Varyings Vert(float4 p : POSITION, float3 normal : NORMAL, float4 tangent : TANGENT,
                          float2 uv : TEXCOORD0, float2 face : TEXCOORD1, float2 depth : TEXCOORD2) {
                Varyings o;
                o.portrait=float4(face,depth)*float4(1000,1000,1000,1);
                o.world=TransformObjectToWorld(p.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                o.tangent=float4(TransformObjectToWorldDir(tangent.xyz),tangent.w*GetOddNegativeScale());
                o.fog=ComputeFogFactor(o.pos.z);
                // The skinned renderer follows the hips. Fade relative to the floor.
                o.height=o.world.y-_FloorY;
                return o;
            }
            float Fleck(float2 p) {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float Stain(float2 p) {
                float2 u=frac(p);
                u=u*u*(3-2*u);
                p=floor(p);
                return lerp(lerp(Fleck(p),Fleck(p+float2(1,0)),u.x),
                            lerp(Fleck(p+float2(0,1)),Fleck(p+1),u.x),u.y);
            }
            // Millimetres in the original Rodin portrait, fixed to the skin through the snap.
            half3 Haunt(half3 lit, half3 base, float4 bind) {
                float2 p=bind.xy-float2(9,0);
                float side=sign(p.x);
                float x=abs(p.x), y=p.y;
                float coarse=Stain(p*.085);
                float fine=Stain(p*.38);
                float grit=Fleck(floor(p*1.5));
                float blot=.54*coarse+.31*fine+.15*grit;
                float wobble=(blot-.5)*9;
                float2 eye=float2(x-45,y-84-side*1.5);
                float orbit=length(eye*float2(.80,1.1))+wobble;
                float bruise=1-smoothstep(17,44,orbit);
                float face=smoothstep(54,83,bind.z)*(1-smoothstep(77,91,x))*(1-smoothstep(115,148,y));
                half3 skin=lit*lerp(half3(.58,.54,.56),half3(1.09,1.02,.96),blot);
                skin*=lerp(half3(1,1,1),half3(.44,.19,.26),bruise);
                // Soot-black sockets with a small, wet, opal centre.
                float glint=length(eye*float2(.82,1.05));
                float hollow=1-smoothstep(14,26,orbit);
                skin=lerp(skin,half3(.001,.001,.002),hollow*.94);
                skin+=half3(.76,.93,.94)*((1-smoothstep(1.25,3.2,glint))+.14*(1-smoothstep(2,7,glint)));
                float tracks=Stain(float2((x+.12*(y-60)+wobble*.52)*.41,y*.035+side*5));
                float run=(1-smoothstep(7,23,abs(x-51)))*smoothstep(13,56,y+wobble)*(1-smoothstep(56,77,y));
                skin*=1-run*smoothstep(.26,.71,tracks+.26*blot)*half3(.78,.95,.94);
                // Dark, uneven gums, aged enamel and broken trails from the lip.
                float mouth=length(float2(x*.41,y-(-4+.0067*x*x)))+wobble*.6;
                float stain=1-smoothstep(17,32,mouth);
                float enamel=smoothstep(.32,.78,base.r)*(1-smoothstep(11,16,y))*(1-smoothstep(15,22,mouth));
                float drip=smoothstep(.53,.78,Stain(float2((p.x+wobble*.28)*.21,y*.015))+.23*fine)
                    *smoothstep(-67,-20,y+wobble)*(1-smoothstep(-18,-6,y))*(1-smoothstep(17,36,x));
                float blood=saturate(stain*(1.25-.68*blot)+drip*.94);
                skin=lerp(skin,skin*half3(.28,.036,.045)+half3(.026,.001,.002)*blot,blood);
                skin=lerp(skin,lit*half3(.74,.60,.44)*(.35+blot),enamel);
                return lerp(lit,skin,face);
            }
            half4 Frag(Varyings i) : SV_Target {
                float hash=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                float w=smoothstep(.03,.30,i.height);
                clip(_Visibility*lerp(.12,1.01,w)-hash-.0001);
                float3 n=normalize(i.normal);
                float3 t=normalize(i.tangent.xyz);
                half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),.65);
                n=normalize(n*detail.z+t*detail.x+cross(n,t)*i.tangent.w*detail.y);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                n*=dot(n,v)<0?-1:1;
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                float key=saturate(.55+.46*dot(n,normalize(float3(.6,.84,.52))));
                float rim=pow(1-saturate(dot(n,v)),3.2);
                float luminous=smoothstep(.84,.98,c.g);
                float grain=1+.011*sin(dot(i.world,float3(525,1300,80)))+.008*sin(i.world.y*1133);
                half3 tint=c*half3(.77,.94,1.06)*(.28+.84*key)*grain;
                tint+=half3(.32,.79,.88)*rim*_Glow*(.14+sqrt(c.g))*(1-w);
                tint+=half3(.28,.78,1)*luminous*.3;
                tint+=half3(.01,.043,.056)*(1-w);
                float4 bind=i.portrait;
                if(bind.y>-92 && bind.y<150 && bind.z>54 && abs(bind.x-9)<92)
                    tint=Haunt(tint,c,bind);
                float joint=bind.w-2*step(1.5,bind.w);
                float throat=(1-smoothstep(42,70,abs(bind.x-5)))*(1-smoothstep(0,48,abs(bind.y+62)));
                throat*=1-smoothstep(44,71,abs(bind.z+23));
                tint*=1-.6*throat;
                tint=lerp(tint,half3(.033,.048,.076)*(.5+.6*key),saturate(joint));
                return half4(MixFog(tint,i.fog),1);
            }
            ENDHLSL
        }
    }
}
