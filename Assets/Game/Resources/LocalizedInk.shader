Shader "Hidden/Hospital/LocalizedInk" {
    Properties { _MainTex("Source", 2D) = "white" {} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Ink;
            int _Mode;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float4 frag(v2f i):SV_Target {
                float4 src = tex2D(_MainTex,i.uv);
                if (_Mode == 1) return float4(_Ink.rgb,src.a);
                if (_Mode == 2) return _Ink;
                float2 p = float2(i.uv.x,1-i.uv.y);
                if (_Mode == 6) {
                    // Preserve the Korean handwriting. Tint only the six masked ink strokes.
                    float2 a = p * float2(1024,1536);
                    bool slot = (a.x>549 && a.x<670 && a.y>175 && a.y<325) ||
                        (a.x<149 && a.y>425 && a.y<1024) ||
                        (a.x>369 && a.x<503 && a.y>1070 && a.y<1220) ||
                        (a.x>686 && a.x<808 && a.y>1290 && a.y<1450);
                    if(slot){
                        float k=1-smoothstep(.08,.66,src.g);
                        float3 red=half3(.8,.095,.13);
                        #ifndef UNITY_COLORSPACE_GAMMA
                            red=GammaToLinearSpace(red);
                        #endif
                        return float4(lerp(src.rgb,red,k),src.a);
                    }
                }
                if (_Mode == 3) {
                    // Keep the tape and margins. Repeat a blank column of the yellow paper.
                    if (p.y>.09 && p.y<.97 && p.x>.033 && p.x<.969)
                        return tex2D(_MainTex,float2(.795+frac(p.x*6)*.155,1-p.y*.285-.108));
                }
                if (_Mode == 4) {
                    // Preserve the hand-drawn grid and title underline.
                    bool cell = p.y>.235 && p.y<.448 && abs(p.y-.344)>.009 &&
                        p.x>.034 && p.x<.966 && abs(p.x-.303)>.006 && abs(p.x-.65)>.006;
                    if (cell || (p.y<.177 && p.x>.20 && p.x<.79) || p.y>.475)
                        return tex2D(_MainTex,float2(.012+frac(p.x*7)*.176,.834+frac(p.y*6)*.16));
                }
                if (_Mode == 5) {
                    // Common speech balloon interior. Keep the border, drops and halftone.
                    if (p.x>.118 && p.x<.897 && p.y>.235 && p.y<.78 && src.a>.9 &&
                        (p.x<.837 || p.y<.593) && (p.x<.86 || p.y<.505) &&
                        (p.x<.76 || p.y<.744) && (p.x<.81 || p.y<.72))
                        return _Ink;
                }
                return src;
            }
            ENDCG
        }
    }
}
