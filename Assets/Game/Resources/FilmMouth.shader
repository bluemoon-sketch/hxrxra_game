Shader "Hidden/Horora/FilmMouth" {
    Properties {
        _Patient("Patient albedo",2D)="white"{}
        _Face("Ocelli",2D)="white"{}
        _Fangs("Fangs",2D)="white"{}
        _Open("Eyelid lift",Range(0,1))=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Pass {
            ZWrite Off
            Cull Off
            Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Face); SAMPLER(sampler_Face);
            TEXTURE2D(_Fangs); SAMPLER(sampler_Fangs);
            TEXTURE2D(_Patient); SAMPLER(sampler_Patient);
            float _Open,_Light;
            struct Varyings {float4 pos:SV_POSITION; float4 face:TEXCOORD0; float2 map:TEXCOORD1; half3 n:TEXCOORD2;};
            Varyings Vert(float3 p:POSITION,float4 face:TEXCOORD1,float2 map:TEXCOORD0,float3 n:NORMAL){
                Varyings o;
                o.pos=TransformObjectToHClip(p);
                o.face=face;
                o.map=map;
                o.n=TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                return o;
            }
            // Lift the surrounding folds away from the slit, exposing the existing
            // lens at full size. All six eye contours share the same animation.
            float2 lid(float2 p,float2 center,float2 axis,float2 radius){
                float2 up=float2(-axis.y,axis.x);
                float2 d=p-center;
                float u=dot(d,axis)/radius.x;
                float y=dot(d,up)/radius.y;
                float fold=saturate(1-u*u);
                float h=sqrt(fold);
                float shift=sign(y)*max(0,h-abs(y)*.50)*(1-_Open);
                return up*(shift*radius.y);
            }
            // Pixel landmarks use the 1254 x 1254 source art before Unity import.
            float2 uv(float2 px){return float2(px.x,1254-px.y)/1254;}
            half4 Frag(Varyings i):SV_Target{
                float2 p=i.face.xy;
                float x=abs(p.x),y=p.y;
                float2 b=float2(521-3.65*p.x,678-2.44*y-max(y-78,0)*1.10+.085*p.x);
                b.x-=sign(p.x)*smoothstep(35,50,x)*38*smoothstep(25,54,y)*(1-smoothstep(62,81,y));
                b.y+=max(y-113,0)*.48;
                // Turn the hair part over the forehead without crossing the source silhouette.
                float crown=smoothstep(112,184,y);
                b.x=lerp(b.x,561-2.65*p.x,crown);
                b.y+=crown*21+35*smoothstep(145,185,y);
                float2 d=lid(b,float2(432,381),float2(.82,.57),float2(23,18))
                        +lid(b,float2(370,414),float2(.91,.42),float2(20,13))
                        +lid(b,float2(297,543),float2(.44,-.90),float2(23,15))
                        +lid(b,float2(577,373),float2(.82,-.57),float2(24,18))
                        +lid(b,float2(637,397),float2(.88,-.47),float2(20,14))
                        +lid(b,float2(766,533),float2(.75,.66),float2(24,15));
                half3 c=SAMPLE_TEXTURE2D_BIAS(_Face,sampler_Face,uv(b+d),-.55).rgb;
                float2 a=float2(505-3.54*p.x,690-3.82*y-1.65*max(-y-52,0));
                half3 teeth=SAMPLE_TEXTURE2D_BIAS(_Fangs,sampler_Fangs,uv(a),-.52).rgb;
                float mouth=(1-smoothstep(29,44,x))*(1-smoothstep(14,27,y));
                c=lerp(c,teeth,mouth);
                // Map the locks around each temple onto the volume of the bob.
                // Pin the roots to the brow and use the rest depth around the ears.
                float z=i.face.z,restY=i.face.w;
                float drop=saturate((148-restY)/210);
                float along=x+.21*max(-z-34,0);
                float band=saturate((along-52)/124);
                float left=smoothstep(-15,35,p.x);
                float2 hair=float2(830+115*band+24*sin(drop*3.3)-87*pow(1-drop,3),354+392*drop);
                hair.y+=left*25+z*.15;
                hair.x+=left*6+9*sin(drop*8+left)+14*smoothstep(.78,1,drop);
                half3 locks=SAMPLE_TEXTURE2D_BIAS(_Face,sampler_Face,uv(hair),-.48).rgb;
                half3 scan=SAMPLE_TEXTURE2D(_Patient,sampler_Patient,i.map).rgb;
                float dark=1-smoothstep(.030,.12,scan.r);
                float sided=smoothstep(52,83,x+.17*max(0,-z-12));
                float margin=smoothstep(263,321,abs(b.x-555));
                float hairline=181+.00167*pow(abs(b.x-560),2);
                float edge=1-smoothstep(hairline,hairline+38,b.y);
                float outer=max(max(margin,edge),1-smoothstep(-108,-48,z));
                float hairMask=max(outer,sided*(1-smoothstep(87,137,restY)));
                float neckMask=(1-smoothstep(-50,-22,z))*(1-smoothstep(-40,-8,restY));
                hairMask*=1-neckMask*(1-dark);
                // Sweep the lighter locks down the lit side in the direction of growth.
                float2 litHair=float2(294-85*band+53*pow(saturate(1-3*drop),2),403+347*drop+z*.20);
                litHair.x+=9*sin(5*drop+band);
                half3 highlights=SAMPLE_TEXTURE2D_BIAS(_Fangs,sampler_Fangs,uv(litHair),-.35).rgb;
                float rim=left*smoothstep(.06,.32,drop)*(1-smoothstep(.62,1,drop));
                locks=lerp(locks,highlights/(1+14*highlights.r),.58*rim);
                float shade=.78+.26*saturate(dot(normalize(i.n),half3(-.53,.4,.68)));
                locks*=shade*(1.16+.22*left)*(.67+.54*smoothstep(0,.028,scan.r));
                c*=1-.42*smoothstep(49,85,x)*(1-smoothstep(35,78,y));
                float underside=1-smoothstep(-91,-45,y-.52*x);
                c*=1-.57*underside;
                float jowl=smoothstep(11,28,x)*(1-smoothstep(-71,-51,y));
                c=lerp(c,max(c,half3(.058,.033,.033)),jowl);
                c=lerp(c,locks,hairMask);

                // Unskew the neck's bind pose to carry skin grain and the two
                // sternocleidomastoid muscles down into the neckline.
                float down=-restY+.35*p.x;
                float center=p.x-.56*(down-100)-14;
                float2 throat=float2(613-2.83*center,1002+1.97*(down-79));
                throat.y+=.32*abs(center)+max(0,85-down)*1.54;
                throat.x+=.23*(z+110);
                half3 skin=SAMPLE_TEXTURE2D_BIAS(_Face,sampler_Face,uv(throat),-.48).rgb;
                float underJaw=smoothstep(54,124,down+.36*abs(center));
                float collar=1-smoothstep(164,202,down);
                float middle=1-smoothstep(50,84,abs(center));
                float painted=collar*middle;
                half3 neck=lerp(scan*half3(.76,.67,.70),skin,painted);
                neck*=shade*lerp(.52,1.22,underJaw);
                float body=neckMask*(1-hairMask);
                c=lerp(c,neck,body);
                float alpha=(1-smoothstep(154,211,x))*smoothstep(-310,-206,z)
                    *smoothstep(-264,-165,restY);
                alpha*=1-body*(1-painted)*smoothstep(77,168,down+abs(center)*.23);
                alpha*=1-smoothstep(74,132,abs(center))*body;
                return half4(c*_Light,alpha);
            }
            ENDHLSL
        }
    }
}
