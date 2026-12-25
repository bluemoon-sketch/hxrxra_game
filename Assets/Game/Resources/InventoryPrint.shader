Shader "Hidden/Horora/InventoryPrint" {
    Properties { _MainTex ("Photo",2D)="white"{} }
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Print
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Exposure;

            half4 Print(v2f_img i) : SV_Target {
                half3 rgb=tex2D(_MainTex,i.uv).rgb;
                // IMGUI composites in display space even when the source is sampled in linear space.
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=LinearToGammaSpace(rgb);
                #endif
                half gray=dot(rgb,half3(.213,.715,.072));
                half3 dye=lerp(gray.xxx,rgb,.18);
                half3 paper=half3(.021,.035,.049)+min(dye*_Exposure,1)*half3(.225,.253,.272);
                return half4(paper,1);
            }
            ENDCG
        }
    }
}
