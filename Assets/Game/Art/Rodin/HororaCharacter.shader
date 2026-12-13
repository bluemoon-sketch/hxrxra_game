Shader "Horora/Character" {
    Properties {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "UniversalMaterialType"="Unlit" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitInput.hlsl"
        #include "HororaFade.hlsl"
        // Tint only the grazing side of the actual hair volumes. Signed
        // facing is interpolated before abs so the transition follows curls.
        half3 HairTint(float2 edge) {
            float facing = abs(edge.x);
            float aa = clamp(fwidth(edge.x)*.68, .05, .37);
            float ink = 1 - smoothstep(.22-aa, .22+aa, facing);
            float shade = 1 - smoothstep(.18, .49, facing);
            return lerp(half3(1,1,1), half3(.52,.20,.26), edge.y*(.72*ink+.28*shade));
        }
        ENDHLSL

        Pass {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CharacterVertex
            #pragma fragment CharacterForward
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitForwardPass.hlsl"
            Varyings CharacterVertex(Attributes input, float3 normalOS : NORMAL, half4 paint : COLOR, out float2 edge : TEXCOORD6) {
                Varyings output = UnlitPassVertex(input);
                float3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(input.positionOS.xyz));
                edge = float2(dot(TransformObjectToWorldNormal(normalOS),view), 1-paint.a);
                return output;
            }
            half4 CharacterForward(Varyings input, float2 edge : TEXCOORD6) : SV_Target {
                ClipHorora(input.positionCS);
                half4 color;
                UnlitPassFragment(input, color);
                color.rgb *= HairTint(edge);
                return color;
            }
            ENDHLSL
        }
        Pass {
            Name "GBuffer"
            Tags { "LightMode"="UniversalGBuffer" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma exclude_renderers gles3 glcore
            #pragma vertex CharacterVertex
            #pragma fragment CharacterGBuffer
            #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitGBufferPass.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutputFormat.hlsl"
            Varyings CharacterVertex(Attributes input, half4 paint : COLOR, out float2 edge : TEXCOORD6) {
                Varyings output = UnlitPassVertex(input);
                float3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(input.positionOS.xyz));
                edge = float2(dot(output.normalWS,view), 1-paint.a);
                return output;
            }
            GBufferFragOutput CharacterGBuffer(Varyings input, float2 edge : TEXCOORD6) {
                ClipHorora(input.positionCS);
                GBufferFragOutput output = UnlitPassFragment(input);
                output.gBuffer0.rgb *= HairTint(edge);
                return output;
            }
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment CharacterDepth
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            half CharacterDepth(Varyings input) : SV_Target {
                ClipHorora(input.positionCS);
                return DepthOnlyFragment(input);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment CharacterNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitDepthNormalsPass.hlsl"
            void CharacterNormals(Varyings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
                #endif
            ) {
                ClipHorora(input.positionCS);
                #ifdef _WRITE_RENDERING_LAYERS
                    DepthNormalsFragment(input, normal, layers);
                #else
                    DepthNormalsFragment(input, normal);
                #endif
            }
            ENDHLSL
        }
        // The bedroom enables casting on the rig. Camera fading must not perforate its shadow.
        Pass {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
