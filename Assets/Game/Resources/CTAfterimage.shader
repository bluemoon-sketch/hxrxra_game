Shader "Hidden/Horora/CTAfterimage" {
    Properties { _MainTex ("Exposure",2D)="black"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Exposed
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Age, _Aspect;
            float2 _Lens;
            float4 _MainTex_TexelSize;

            half Luma(float2 uv){
                return dot(tex2D(_MainTex,uv).rgb,half3(.24,.68,.08));
            }

            half4 Exposed(v2f_img i):SV_Target{
                float2 p=(i.uv-_Lens)*float2(_Aspect,1);
                float radius=length(p);
                // The edges recover first. The optical burst on the model
                // ends much sooner than the imprint on the player's vision.
                float white=1-smoothstep(.075,.34+.13*exp2(-radius*5),_Age);
                float fade=1-smoothstep(.18,1.65,_Age);
                float2 stepUV=abs(_MainTex_TexelSize.xy)*(1.1+2.4*_Age);
                half key=Luma(i.uv);
                half blur=.25*(Luma(i.uv+stepUV)+Luma(i.uv-stepUV)
                              +Luma(i.uv+float2(stepUV.x,-stepUV.y))
                              +Luma(i.uv+float2(-stepUV.x,stepUV.y)));
                half value=saturate(.48*key+.52*blur);
                float imprint=smoothstep(.025,.94,value)*fade;
                float spot=exp2(-dot(p,p)*85)*fade;
                float haze=exp2(-radius*5.2)*fade;
                // Cool residual silhouettes with a darker violet centre as
                // the initial warm overexposure recedes.
                half3 tint=lerp(half3(.46,.77,1),half3(.18,.046,.29),smoothstep(.28,.85,_Age));
                half3 color=tint*(.28*imprint+.18*spot)+half3(.95,.63,.42)*(.19*haze*fade);
                half alpha=.4*imprint+.22*spot+.2*haze*fade;
                return lerp(half4(color,alpha),half4(1,1,1,1),white);
            }
            ENDCG
        }
        // Live scene only. The frozen exposure and HUD stay steady above it.
        Pass {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Dazed
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float _Age,_Seed;
            float3 Scatter(float2 cell){
                float3 h=frac(cell.xyx*float3(.1031,.103,.0973)+_Seed);
                h+=dot(h,h.yzx+33.33);
                return frac((h.xxy+h.yzz)*h.zyx);
            }
            // Flatten each bead along the spray direction, with a small wet highlight.
            float2 Spray(float2 p,float density,float t){
                float2 grid=p*density;
                float3 h=Scatter(floor(grid));
                float2 q=frac(grid)-(.25+.5*h.xy);
                float2 dir=normalize(p+.0001);
                q=float2(dot(q,dir)*.66,dot(q,float2(-dir.y,dir.x)));
                float size=(.024+.128*h.z*h.z)*smoothstep(.09*h.y,.09*h.y+.06,t);
                float aa=max(.003,fwidth(grid.y));
                float bead=(1-smoothstep(size-aa,size+aa,length(q)))*step(.42,h.x)*step(.001,size);
                float shine=1-smoothstep(.01,.055,length(q+size*float2(.43,.38)));
                return float2(bead,bead*shine);
            }
            half4 Dazed(Varyings i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float2 axis=uv-.5;
                float2 p=axis*float2(_ScreenParams.x/_ScreenParams.y,1);
                float r=length(p);
                float t=max(0,_Age-.19);
                float pulse=smoothstep(0,.16,t)*(1-smoothstep(.18,1.19,t));
                float wave=sin(t*9-r*5);
                float2 warped=uv+axis*(.026*wave-.026)*pulse;
                warped.x+=.008*sin(t*10+axis.y*5)*pulse;
                float2 split=(axis*.010+float2(.0018,.0006))*pulse;
                half4 scene=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,warped,0);
                scene.r=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,warped+split,0).r;
                scene.b=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,warped-split,0).b;
                float2 sprayUV=p/lerp(.72,1,smoothstep(0,.22,t));
                float2 beads=Spray(sprayUV,9,t)+.67*Spray(sprayUV,26,t);
                float edge=smoothstep(.24,.72,r);
                float fade=1-smoothstep(.52,1.44,t);
                half3 red=half3(.20,.002,.005)+beads.y*half3(.28,.064,.045);
                scene.rgb=lerp(scene.rgb,red,edge*fade*saturate(.84*beads.x+.11*pulse));
                return scene;
            }
            ENDHLSL
        }
    }
}
