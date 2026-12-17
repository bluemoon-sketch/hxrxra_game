Shader "Hidden/Horora/WardenTile" {
    Properties {
        [MainTexture] _BaseMap("Tile",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(.72,.70,.64,1)
        _Smoothness("Smoothness",Float)=.32
        _Metallic("Metallic",Float)=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment Tile
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            float4 _BreakPoint;
            half4 Tile(Varyings i):SV_Target {
                half4 color;
                LitPassFragment(i,color);
                // Differentiate the pale glazed face from the porous broken sides.
                float3 n=normalize(i.normalWS);
                float3 local=TransformWorldToObjectNormal(n);
                float glaze=smoothstep(.75,.97,abs(local.y));
                float3 toCrack=_BreakPoint.xyz-i.positionWS;
                float3 lightDir=toCrack*rsqrt(.01+dot(toCrack,toCrack));
                float3 eye=GetWorldSpaceNormalizeViewDir(i.positionWS);
                float gleam=pow(saturate(dot(reflect(-lightDir,n),eye)),12);
                float bounce=saturate(dot(n,lightDir));
                float cool=saturate(dot(n,float3(.38,.84,.39)));
                color.rgb*=lerp(.53,1,glaze);
                color.rgb+=float3(.052,.064,.076)*cool*(.25+.75*glaze);
                color.rgb+=float3(1,.32,.087)*_BreakPoint.w*(.018+.71*bounce+gleam*glaze);
                return color;
            }
            ENDHLSL
        }
    }
}
