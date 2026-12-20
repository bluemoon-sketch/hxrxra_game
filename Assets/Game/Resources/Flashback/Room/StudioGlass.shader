Shader "Horora/StudioGlass"
{
    Properties
    {
        [MainTexture] _BaseMap("Tower glass", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Smoothness("Glass smoothness", Range(0,1)) = 0.55
        _Metallic("Metallic", Range(0,1)) = 0
        _FanSpeed("Rotor speed (RPM)", Range(0,150)) = 56
        _RingLight("Pink LEDs", Range(0,2)) = 0.75
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "StudioGlass"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            float _FanSpeed, _RingLight;

            void Tower(float2 uv, inout SurfaceData surface)
            {
                // Work in the source atlas coordinates so the rotors stay circular.
                const float2 size = float2(1774,887);
                float2 pixel = uv * size;
                float row = clamp(round((pixel.y-159.0)/278.5),0.0,2.0);
                float2 center = float2(179.0,159.0 + row*278.5);
                float2 p = pixel-center;
                float r = length(p);
                float t = _Time.y;
                float s,c;
                sincos(t*_FanSpeed*(TWO_PI/60.0) + row*1.63, s,c);
                float2 bladeUV = (center + float2(c*p.x-s*p.y, s*p.x+c*p.y))/size;
                // Sample with the panel gradients at the stationary/rotating boundary.
                half3 rotor = SAMPLE_TEXTURE2D_GRAD(_BaseMap,sampler_BaseMap,bladeUV,ddx(uv),ddy(uv)).rgb;
                float mask = smoothstep(41,45,r)*(1-smoothstep(132,135,r));
                surface.albedo = lerp(surface.albedo,rotor*_BaseColor.rgb,mask);

                float phase = 1.95*t + row*1.17;
                float sweep = saturate(dot(p/max(r,1),float2(cos(phase),sin(phase))));
                float ring = 1-smoothstep(5,15,abs(r-141));
                float glow = 0.55 + 0.16*sin(2.65*t-row*0.85) + 0.64*pow(sweep,12);
                surface.emission = _RingLight * surface.albedo *
                    (mask*half3(.27,.13,.19) + ring*glow*half3(1.55,.58,.94));
            }

            // The side panel uses a separate island in the same printed atlas.
            float Strip(float2 p, float2 lo, float2 hi)
            {
                float2 d = min(p - lo, hi - p);
                return smoothstep(-1.8,1.8,min(d.x,d.y));
            }

            float Pulse(float phase)
            {
                float wave = .5 + .5*cos(phase);
                return wave*wave*wave;
            }

            void Interior(float2 uv, inout SurfaceData surface)
            {
                const float2 size = float2(1774,887);
                float2 pixel = uv*size;
                float2 p = float2(pixel.x, size.y-pixel.y);
                float t = _Time.y;

                // Rear exhaust. Leave the metal hub, frame and screw heads fixed.
                float2 fan = pixel - float2(566,659);
                float r = length(fan);
                float s,c;
                sincos(t*_FanSpeed*(TWO_PI/60.0)*.89,s,c);
                float2 bladeUV = (float2(566,659)+float2(c*fan.x-s*fan.y,s*fan.x+c*fan.y))/size;
                half3 rotor = SAMPLE_TEXTURE2D_GRAD(_BaseMap,sampler_BaseMap,bladeUV,ddx(uv),ddy(uv)).rgb;
                float blades = smoothstep(40,45,r)*(1-smoothstep(129,134,r));
                surface.albedo = lerp(surface.albedo,rotor*_BaseColor.rgb,blades);
                float halo = 1-smoothstep(6,17,abs(r-141));
                float exhaust = halo*(.48+.34*Pulse(2.65*t))+.19*blades;

                // A slow travelling highlight on the pump, with a softer centre.
                float2 pump = p - float2(1051,264);
                float radius = length(pump);
                float sweep = saturate(dot(pump/max(radius,1),float2(cos(1.7*t),sin(1.7*t))));
                float bezel = 1-smoothstep(5,13,abs(radius-93));
                float water = bezel*(.45+.94*pow(sweep,8)) +
                    (1-smoothstep(74,88,radius))*(.09+.22*Pulse(2.1*t));

                // Bright traces follow the two DIMMs and graphics card. The dark
                // cooling hoses and cables in front of them stay unlit.
                float ramA = Strip(p,float2(1256,115),float2(1279,451));
                float ramB = Strip(p,float2(1303,115),float2(1327,451));
                float ram = ramA+ramB;
                float memory = ram*(.44+1.32*Pulse(3.5*t+.017*p.y+ramB*1.2));
                float gpu = Strip(p,float2(505,549),float2(1180,564));
                float trace = gpu*(.46+1.3*Pulse(.011*p.x-3.1*t));
                float radiator = Strip(p,float2(1678,76),float2(1690,630));
                float intake = radiator*(.21+.68*Pulse(2.6*t+.015*p.y));
                half3 pink = half3(1.42,.48,.91);
                half3 lilac = half3(.79,.54,1.64);
                half3 light = pink*(exhaust+trace+intake) + lerp(pink,lilac,.5+.5*sin(1.16*t))*(water+memory);
                surface.emission = _RingLight*surface.albedo*light*smoothstep(.08,.50,surface.albedo.r);
            }

            float Disc(float2 p,float radius,float aa)
            {
                return 1-smoothstep(radius-aa,radius+aa,length(p));
            }

            // Additional UV tiles on the original webcam mark the fascia, barrel, optic and foot.
            void Webcam(float2 uv, inout SurfaceData surface)
            {
                float2 p=(frac(uv)-.5)*150;
                float r=length(p);
                float aa=max(.12,.55*fwidth(r));
                if (uv.x > 5)
                {
                    float edge=1-smoothstep(.006,.016,abs(uv.y-.088));
                    surface.albedo=lerp(half3(.76,.50,.55),half3(.49,.24,.21),edge);
                    surface.metallic=edge*.55;
                    surface.smoothness=.38;
                }
                else if (uv.x < 3)
                {
                    float led=Disc(p-float2(-46,0),2.2,aa);
                    float mic=Disc(abs(p-float2(46,0))-float2(0,3.2),1.45,aa);
                    surface.albedo=lerp(half3(.86,.72,.74),half3(.035,.024,.034),mic);
                    surface.albedo*=lerp(.67,1.0,smoothstep(26,32,r));
                    surface.emission=led*half3(1.35,.14,.33);
                    surface.smoothness=.34;
                }
                else if (uv.x < 4)
                {
                    float trim=1-smoothstep(.52-aa,.52+aa,abs(r-23.3));
                    float thread=1-smoothstep(.36-aa,.36+aa,abs(r-18.7));
                    surface.albedo=lerp(half3(.024,.022,.034),half3(.70,.38,.35),trim)
                        + thread*half3(.09,.07,.08);
                    surface.metallic=.58;
                    surface.smoothness=.52;
                }
                else
                {
                    float inner=Disc(p,8,aa);
                    float glint=Disc(p-float2(-5,6),2.4,aa)+.65*Disc(p-float2(-1,8),1,aa);
                    float arc=Disc(p,13,aa)*(1-Disc(p-float2(-2,2),13,aa));
                    surface.albedo=lerp(half3(.032,.06,.11),half3(.003,.005,.015),inner);
                    surface.emission=glint*half3(.59,.72,.86)+arc*half3(.07,.09,.18);
                    surface.smoothness=.92;
                }
            }

            void StudioSurface(float2 uv, out SurfaceData surface)
            {
                InitializeStandardLitSurfaceData(uv,surface);
                if (uv.x>2) Webcam(uv,surface);
                else if (uv.x<.196) Tower(uv,surface);
                else Interior(uv,surface);
            }
            #define InitializeStandardLitSurfaceData StudioSurface
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
