Shader "Horora/BedroomCharacter" {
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
        // Keep the unlit portrait and camera dither, but cast a continuous silhouette.
        UsePass "Horora/Character/Unlit"
        UsePass "Horora/Character/GBuffer"
        UsePass "Horora/Character/DepthOnly"
        UsePass "Horora/Character/DepthNormalsOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
