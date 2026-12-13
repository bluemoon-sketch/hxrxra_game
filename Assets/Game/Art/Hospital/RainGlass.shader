Shader "Horora/RainGlass" {
 Properties {
    _BaseMap("Mineral film",2D)="white"{}
    _Night("Sky",2D)="black"{}
    _Wet("Exposure to rain",Float)=1
 }
 SubShader {
    Tags {"Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"}
    Pass {
        Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Night); SAMPLER(sampler_Night);
        float _Wet;
        float _InjectionFracture;
        float glassSeed(float n){return frac(sin(n*78.231+7.41)*4315.564);}
        // A star of long radial splits crossed by short, broken arcs at the impact site.
        float splinter(float2 p,float radius,float count,float offset){
            float ring=radius*18;
            float l=floor(ring);
            float a=(atan2(p.y,p.x)*.159155+.5)*count+offset;
            float k=floor(a);
            float grain=lerp(glassSeed(l+offset),glassSeed(l+1+offset),frac(ring));
            float edge=frac(a)-.18-.62*glassSeed(k+offset)+.13*(grain-.5);
            float splitDist=abs(edge)*radius*(6.283/count);
            float arc=abs(frac(ring*.47+glassSeed(k)*2+edge*.65)-.5)*.115;
            if(glassSeed(k+floor(ring*.47+glassSeed(k)*2+edge*.65)*11)>.63)
                splitDist=min(splitDist,arc);
            float aa=max(.0007,fwidth(radius)*.68);
            return (1-smoothstep(.0005,.001+aa,splitDist))*(1-smoothstep(.1,.28+.59*glassSeed(k+41),radius));
        }
        struct V {float4 cs:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;};
        V vert(float4 p:POSITION,float3 n:NORMAL){
            V o;o.p=TransformObjectToWorld(p.xyz);o.cs=TransformWorldToHClip(o.p);o.n=TransformObjectToWorldNormal(n);return o;
        }
        half4 frag(V i):SV_Target{
            float3 v=GetWorldSpaceNormalizeViewDir(i.p);
            float3 n=normalize(i.n);
            float2 uv=float2(abs(n.x)>.6?i.p.z:i.p.x,i.p.y);
            float a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*float2(.818,.52)).g;
            float dirt=saturate((.52-a)*2.25);
            float w=_Wet+step(i.p.z,0);
            float drip=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*float2(6,.36)+float2(0,_Time.y*.023)).g;
            float3 ray=reflect(-v,normalize(n+float3(.024*w*(.6-drip),.022*dirt,0)));
            float2 sky=float2(atan2(ray.z,ray.x)*.159155+.5,.5+asin(ray.y)*.31831);
            float3 light=SAMPLE_TEXTURE2D(_Night,sampler_Night,sky).rgb;
            float edge=pow(1-saturate(dot(v,n)),3);
            float scatter=dirt*.17+w*max(.42-drip,0)*.39;
            half4 pane=half4(.24*light+float3(.021,.042,.054)*(.52+edge+scatter*4),saturate(.115+.57*edge+scatter));
            if(_InjectionFracture>0 && i.p.x>15.7 && i.p.z>26.16 && i.p.z<27.49 && i.p.y<2.65){
                float2 p=uv-float2(26.87,1.62);
                float r=length(p);
                float crack=max(splinter(p,r,16,0),splinter(p,r*2.37,23,8)*.85);
                crack=max(crack,(1-smoothstep(.004,.06,r))*.68)*saturate((_InjectionFracture-r)*12);
                pane=lerp(pane,half4(.54,.7,.76,.94),crack);
            }
            return pane;
        }
        ENDHLSL
    }
 }
}
