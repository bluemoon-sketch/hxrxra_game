Shader "Hidden/Horora/StaffBadge" {
    Properties {
        _MainTex ("Print",2D)="white"{}
        _Finish ("Metallic (R), Smoothness (A)",2D)="black"{}
        [HideInInspector] _Jewelry ("Jewelry", Float)=0
        [HideInInspector] _Inscription ("Inscription", 2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Laminate
            sampler2D _MainTex;
            sampler2D _Finish, _Inscription;
            float _Jewelry;
            float4x4 _ObjectToClip, _Orientation;
            struct Surface {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 offset3 : TEXCOORD2;
                float2 inscription : TEXCOORD3;
            };
            Surface Project(float4 vertex : POSITION, float2 uv : TEXCOORD0, float3 normal : NORMAL, float2 inscription : TEXCOORD1) {
                Surface o;
                o.position=mul(_ObjectToClip,vertex);
                o.uv=uv;
                o.inscription=inscription;
                o.normal=normalize(mul((float3x3)_Orientation,normal));
                o.offset3=mul(_Orientation,vertex).xyz;
                return o;
            }
            half4 Laminate(Surface i) : SV_Target {
                float3 n=normalize(i.normal);
                float3 light=normalize(float3(-.32,.54,-1));
                float diffuse=saturate(dot(n,light));
                float3 halfVector=normalize(light+normalize(float3(-i.offset3.xy,-.32)));
                float glint=pow(saturate(dot(n,halfVector)),80);
                half3 ink=tex2D(_MainTex,i.uv).rgb;
                half2 finish=tex2D(_Finish,i.uv).ra;
                half3 glaze=ink*(.52+.48*diffuse)+half3(.15,.17,.18)*glint;
                if(finish.x>0){
                    // Two broad light sources reflected in the rolled metal ends.
                    float3 r=reflect(float3(0,0,1),n);
                    float key=dot(r,normalize(float3(-.83,.43,-.35)));
                    float rim=dot(r,normalize(float3(.94,-.1,.32)));
                    float soft=pow(saturate(key),6);
                    float sheen=pow(saturate(key),48)+.7*pow(saturate(rim),30);
                    float edge=pow(saturate(1-abs(n.z)),3);
                    half3 brass=ink*(.32+.65*diffuse+.87*soft+.54*edge)
                              +half3(1,.81,.55)*(.06*glint+.8*finish.y*sheen)*saturate(ink.r*3);
                    glaze=lerp(glaze,brass,saturate(2*finish.x));
                }
                if(_Jewelry<.5)return half4(glaze,1);
                // A dark horizon and tall light panels reflected in the polished band.
                float3 view=normalize(float3(i.offset3.xy,.37));
                float3 r=reflect(view,n);
                float horizon=dot(r,normalize(float3(.25,.94,-.18)));
                float side=dot(r,normalize(float3(.91,-.25,.33)));
                float panel=1-smoothstep(.19,.31,abs(side+.52));
                float strip=1-smoothstep(.025,.09,abs(side-.63));
                float rim=1-smoothstep(.012,.065,abs(horizon-.31));
                float floorLight=.48*exp(-5*abs(horizon+.51));
                float ceiling=.83*smoothstep(.09,.69,horizon);
                float skylight=panel*smoothstep(-.27,.33,horizon);
                float bounce=.032+floorLight+ceiling+.22*panel+strip*.41;
                float gloss=1.28*skylight+.95*strip+.86*rim+1.7*glint;
                float fresnel=pow(1-saturate(abs(dot(n,view))),4);
                float3 metal=lerp(float3(1,.60,.19),float3(1,.92,.75),fresnel);
                float occlusion=saturate(.16+1.14*ink.r);
                float3 gold=metal*(.68*bounce+.025+.072*diffuse)*occlusion
                           +float3(1,.82,.52)*gloss*occlusion;
                // The stone has neutral albedo. Its cut faces catch different parts of the room.
                float stone=smoothstep(.58,.85,ink.b/max(.01,ink.r));
                float3 face=normalize(cross(ddx(i.offset3),ddy(i.offset3)));
                float3 ray=reflect(view,face);
                float facet=dot(ray,normalize(float3(.75,.42,-.65)));
                float flash=pow(saturate(1-abs(facet-.43)),14);
                float fire=.5+.5*cos(facet*14+ray.y*5);
                float3 gem=lerp(float3(.055,.078,.13),float3(.86,.94,1),fire*fire)
                           +float3(1,.87,.67)*flash*1.12+.12*ink+.27*glint;
                glaze=lerp(gold,gem,stone);
                float2 stamp=1-i.inscription;
                half cut=tex2D(_Inscription,stamp).r;
                half bevel=tex2D(_Inscription,stamp+float2(.002,.009)).r;
                glaze=lerp(glaze+half3(.54,.38,.17)*saturate(bevel-cut),half3(.026,.009,.002),cut);
                return half4(glaze,1);
            }
            ENDHLSL
        }
    }
}
