Shader "Hidden/Horora/WatcherDetail"
{
    Properties { _BaseMap("Internist skin", 2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WardClip.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct In { float4 pos:POSITION; half3 n:NORMAL; half4 color:COLOR; float2 bindUV:TEXCOORD0; float4 skin:TEXCOORD1; };
            struct Out { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 color:COLOR; float2 bindUV:TEXCOORD2; float4 skin:TEXCOORD3; };
            Out Vert(In i)
            {
                Out o;
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.color = i.color;
                o.bindUV = i.bindUV;
                o.skin = i.skin;
                return o;
            }
            half3 Shine(Light l, half3 n, half3 eye, half4 paint)
            {
                half gloss = pow(saturate(dot(n,SafeNormalize(eye+l.direction))),72.0);
                return (paint.rgb * saturate(.22+.78*dot(n,l.direction)) + paint.a*.32*gloss)
                    * l.color * l.distanceAttenuation * l.shadowAttenuation;
            }
            // Anchor the mottling to the resting skin, including during jaw stretch.
            float Freckle(float2 p)
            {
                float3 h = frac(p.xyx*float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float Mottle(float2 p)
            {
                float2 g=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(Freckle(g),Freckle(g+float2(1,0)),t.x),
                    lerp(Freckle(g+float2(0,1)),Freckle(g+1),t.x),t.y)-.5;
            }

            // Paired trough and rounded lip, in millimetres on the resting face.
            float Fold(float dist, float width)
            {
                float d=dist/width;
                return exp2(-1.7*d*d)-.34*exp2(-1.55*(d-1.6)*(d-1.6));
            }
            float AgeLines(float2 p)
            {
                float x=p.x, y=p.y, a=abs(x);
                float fine=Mottle(p*.19), deep=Mottle(p*.042);
                float jitter=2.4*deep+.94*fine;
                float relief=0;
                if(y>9)
                {
                    // Lateral brow arcs fade out at slightly different lengths.
                    float v=y+.0037*x*x+1.36*sin(.084*x+.2)+jitter+.77*sin(.21*x+.15*y);
                    relief+=(Fold(v-36+.8*sin(.13*x),1.45)*.95
                           + Fold(v-44+.9*cos(.085*x),1.05)*.88
                           + Fold(v-51-.9*sin(.11*x),1.32)
                           + Fold(v-59-1.7*cos(.076*x),.95)*.76
                           + Fold(v-65+.8*sin(.097*x),.77)*.55)
                           *(1-smoothstep(30,62,a+5*deep))*(.83+.29*sin(.15*x+.12*y)+.16*sin(.32*x-.25*y));
                    float pinch=a-5.1-.018*(y-10)*(y-10)+jitter+1.5*sin(.185*y+.3*x);
                    relief+=(Fold(pinch,1.25)+.36*Fold(pinch-6.3,.94))*
                        smoothstep(9,17,y)*(1-smoothstep(20,35,y));
                }
                if(y<24 && y>-58)
                {
                    float eye=a-44;
                    float lid=y-.010*eye*eye-.14*eye+jitter*.67;
                    relief+=(1.2*Fold(lid+12.5,1.33)+1.1*Fold(lid+16.8,1.02)+.62*Fold(lid+21.4,.88))
                        *(1-smoothstep(9,26,abs(eye)));
                    float ray=a-56;
                    relief+=(Fold(y+1+.23*ray+jitter,.86)+Fold(y-3-.21*ray+jitter,.85)
                        +Fold(y+4+.57*ray+jitter,.89))*smoothstep(0,7,ray)*(1-smoothstep(15,27,ray))*1.05;
                    relief+=Fold(y-16+.013*eye*eye+jitter,1.42)*(1-smoothstep(10,23,abs(eye)))*.82;
                    relief+=Fold(y+24-.22*ray+.012*eye*eye+jitter,.86)*.43*smoothstep(-12,1,ray)*(1-smoothstep(11,22,ray));
                }
                if(y<-34)
                {
                    float l=abs(x+3.5);
                    float smile=l-(45-.012*(y+97)*(y+97))+jitter-1.12*sin(y*.24+.25*x);
                    relief+=(Fold(smile,2.3)*.97+.32*Fold(smile-5,.91))
                        *smoothstep(-108,-89,y)*(1-smoothstep(-74,-54,y));
                    float jaw=l+.32*(y+102)+jitter;
                    relief+=(Fold(jaw-34,1.18)*.62+.33*Fold(jaw-40,.95))
                        *smoothstep(-132,-109,y)*(1-smoothstep(-104,-87,y));
                    relief+=Fold(y+120-.009*l*l+jitter,1.35)*.68*(1-smoothstep(8,25,l));
                }
                return relief;
            }
            half4 Frag(Out i):SV_Target
            {
                WardClip(i.ws);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.ws);
                half3 n=normalize(i.n);
                if (dot(n,eye)<0) n=-n;
                half4 paint=half4(SRGBToLinear(i.color.rgb),i.color.a);
                float2 p=i.bindUV*1000;
                half3 source=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.skin.xy).rgb;
                half skin=saturate(i.skin.w);
                half fromMap=saturate(i.skin.z);
                paint.rgb=lerp(paint.rgb,source,fromMap);
                // The chestpiece carries disc coordinates in the spare skin channel.
                if(i.skin.z < -.5)
                {
                    float r=length(i.skin.xy);
                    float aa=clamp(fwidth(r),.006,.09);
                    float front=smoothstep(-.88,-.75,i.skin.w);
                    float ring=1-smoothstep(.79-aa,.79+aa,r);
                    float seam=1-smoothstep(.012,.012+aa,abs(r-.726));
                    float wear=Mottle(i.skin.xy*52);
                    half3 steel=half3(.32,.342,.346)*(.87+.13*wear);
                    half3 membrane=half3(.092,.105,.113)*(.96+.13*wear);
                    half3 rubber=half3(.019,.017,.017);
                    float gasket=smoothstep(.912-aa,.912+aa,r);
                    paint.rgb=lerp(lerp(steel,membrane+seam*.105,ring*front),rubber,gasket);
                    paint.a=lerp(lerp(.86,.23,ring*front),.08,gasket);
                }
                float height=0;
                if(skin>.001)
                {
                    float grain=Mottle(p*.63)+.62*Mottle(p*1.12);
                    float mottling=Mottle(p*.118)+.6*Mottle(p*.23);
                    float spots=smoothstep(.29,.48,Mottle(.2*p)+.29*Mottle(.74*p));
                    float lines=AgeLines(p);
                    float capillary=smoothstep(.15,.52,mottling+grain*.43);
                    lines+=capillary*.19;
                    float wear=saturate(1-.45*fromMap);
                    float groove=lines*wear*(.92+.26*mottling+.14*grain);
                    half3 stain=half3(1,.933,.876)*(.96+.16*grain+.24*mottling);
                    stain*=1-half3(.19,.29,.34)*spots;
                    stain*=clamp(1-.56*groove,.29,1.21);
                    paint.rgb*=lerp(1,stain,skin);
                    height=skin*(.036*grain-.52*groove);
                }
                // Screen derivatives keep the furrows attached to the deformed face.
                float3 dx=ddx(i.ws)*1000, dy=ddy(i.ws)*1000;
                float3 u=cross(dy,n), v=cross(n,dx);
                float det=dot(dx,u);
                float3 gradient=(u*ddx(height)+v*ddy(height))*sign(det)/max(abs(det),1e-4);
                n=normalize(n-clamp(gradient,-.7,.7)*skin);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.ws;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                half3 col=Shine(GetMainLight(TransformWorldToShadowCoord(i.ws)),n,eye,paint);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    col+=Shine(GetAdditionalLight(lightIndex,i.ws,half4(1,1,1,1)),n,eye,paint);
                LIGHT_LOOP_END
                #endif
                col=col/(1+.78*max(0,max(col.r,max(col.g,col.b))-.5));
                col+=paint.rgb*(SampleSH(n)+half3(.083,.098,.135)*saturate(.5+.5*dot(n,eye)));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
