Shader "Horora/MountainNight" {
 Properties {
    _BaseMap("Rodin albedo",2D)="white"{}
    _Surface("Surface",Float)=0
    _Car("Car position",Vector)=(0,0,0,0)
    _Mist("Horizon",Color)=(.19,.26,.35,1)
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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _Car, _Mist;
        float _Surface;
        CBUFFER_END
        struct V {float4 cs:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
        V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
            V o; o.pos=TransformObjectToWorld(p.xyz);
            o.n=TransformObjectToWorldNormal(n);o.uv=uv;
            // Give the road and the trees the same bend in the distance.
            if(_Surface<2.5){
                float d=min(100,abs(o.pos.z-_Car.z));
                float curve=.0019*sin(_Car.w*.012+.56);
                o.pos.x+=d*d*curve;
                o.n.z-=o.n.x*2*d*curve*sign(o.pos.z-_Car.z);
            }
            o.cs=TransformWorldToHClip(o.pos);return o;
        }
        half4 frag(V i):SV_Target{
            float3 p=i.pos-_Car.xyz;
            float3 v=GetWorldSpaceNormalizeViewDir(i.pos);
            float3 n=normalize(i.n);
            if(dot(n,v)<0)n=-n;
            float3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
            float3 reflected=reflect(-v,n);
            float moon=saturate(dot(n,normalize(float3(-.63,.87,.36))));
            float rim=pow(saturate(1-dot(n,v)),3);
            float light=.58+.24*sin(_Car.w*.57)+.18*cos(_Car.w*.98);
            float3 c;
            if(_Surface<2.5){
                float forward=max(0,p.z-1.8);
                float beam=smoothstep(1.6,3,p.z)*exp2(-forward*.073);
                float across=abs(p.x)/(.96+forward*.24);
                beam*=exp(-1.3*across*across)*saturate(2.8-p.y);
                c=base*(float3(.065,.105,.175)*(.5+moon)+float3(1.5,1.65,1.8)*beam);
                if(_Surface<.5){
                    // Luminous edge paint and the pool of light reflected by wet asphalt.
                    float x=abs(p.x+1.86-p.z*p.z*.0019*sin(_Car.w*.012+.56));
                    float lines=1-smoothstep(.052,.072,abs(x-.115));
                    lines*=step(p.y,.08);
                    c=lerp(c,float3(.36,.205,.026)*(.16+1.14*beam),lines);
                    float band=exp(-abs(abs(p.x)-.65)*2.2);
                    float shadow=length(float2(p.x/1.31,p.z/2.85));
                    c*=lerp(.09,1,smoothstep(.64,1.1,shadow));
                    float grain=frac(52.982*frac(dot(floor(i.pos.xz*30),float2(.06711,.00584))));
                    c+=float3(.043,.065,.092)*pow(saturate(n.y),8)*rim*(.25+.54*base.r);
                    c+=band*(float3(.17,.24,.31)*beam*exp2(-forward*.08)+float3(.085,.0015,.0007)*smoothstep(1.9,2.6,-p.z)*exp2(min(0,p.z+2.6)*.65));
                    c*=lerp(.78,1.12,grain)*lerp(.08,1,smoothstep(.72,1.15,shadow));
                }
                float dist=distance(i.pos,_WorldSpaceCameraPos);
                float haze=1-exp2(-pow(dist*(_Surface>1.5?.011:.02),1.66));
                c=lerp(c,_Mist.rgb,haze);
            }else if(_Surface<3.5){
                // Pink clear coat, smoked glazing and blurred revolving wheel spokes.
                float pink=smoothstep(.02,.22,base.r-base.g);
                float3 paint=base*lerp(float3(.64,.78,1),float3(1.18,.58,.94),pink);
                c=paint*(.245+.31*moon+.16*light);
                float stripe=pow(saturate(.5+.5*sin(9*reflected.x+reflected.z*5+_Car.w*.35)),8);
                c+=float3(.39,.56,.76)*(rim*.28+(.033+.12*stripe)*smoothstep(-.1,.52,reflected.y));
                float wheel=length(float2(p.y-.35,p.z-(p.z>0?1.19:-1.245)));
                if(abs(p.x)>.70&&wheel<.35){
                    float spoke=.11+.09*smoothstep(.14,.22,wheel)+.014*sin(_Car.w*3+wheel*8);
                    float ring=1-smoothstep(.245,.285,wheel);
                    c=lerp(c,float3(.70,.83,1)*(.012+ring*spoke),1-smoothstep(.295,.35,wheel));
                }
                float side=abs(p.x);
                if(p.z>1.63&&p.y>.49&&p.y<.76&&side>.43&&pink<.42)
                    c+=smoothstep(.026,.11,base.g)*float3(2.6,3.5,4.2);
                // Pink paint is red-dominant too. The lenses have very little blue.
                float lensRed = (base.r-max(base.g,base.b))/max(.025,base.r);
                float lens = smoothstep(.60,.85,lensRed)*smoothstep(.024,.12,base.r);
                lens *= smoothstep(.31,.41,side)*smoothstep(1.66,1.84,-p.z);
                lens *= smoothstep(.56,.65,p.y)*(1-smoothstep(.93,1.03,p.y));
                c+=float3(1.45,.014,.005)*lens;
            }else{
                // The original cluster flanks a live digital readout.
                float3 q=i.pos-GetObjectToWorldMatrix()._m03_m13_m23;
                float cluster=step(-.115,q.z)*step(q.z,.1)*step(abs(q.y),.075)*step(abs(q.x),.185);
                float dial=cluster*(1-smoothstep(.06,.073,length(q.xy)));
                c=base*float3(.43,.56,.73)*(.54+.32*moon+.54*light);
                c+=float3(.12,.22,.32)*rim*(.2+.25*light);
                c+=float3(.83,.018,.045)*smoothstep(.035,.21,base.r-base.g);
                c+=cluster*base*.63;
                c=lerp(c,float3(.002,.006,.009),dial);
                float2 face=q.xy*float2(1,1.14);
                float ring=1-smoothstep(.0005,.0013,abs(length(face)-.056));
                float angle=atan2(face.x,face.y);
                c+=cluster*ring*step(abs(angle),2.35)*lerp(float3(.12,.29,.36),float3(1,.04,.12),smoothstep(.6,1.6,angle));
            }
            return half4(c,1);
        }
        ENDHLSL
    }
 }
}
