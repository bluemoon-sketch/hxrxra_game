using System;
using UnityEditor;
using UnityEngine;

// Grade the blood pigment before Unity generates the compressed mip chain.
// Luminol samples the same glyphs' alpha, so only change RGB.
internal sealed class BloodGlyphImporter : AssetPostprocessor {
    const string Prefix="Assets/Game/Art/BloodDigits/Materials/Blood";

    public override uint GetVersion()=>1;

    void OnPostprocessTexture(Texture2D texture){
        if(assetPath.Length!=Prefix.Length+5 || !assetPath.StartsWith(Prefix,StringComparison.Ordinal)
            || !assetPath.EndsWith(".png",StringComparison.Ordinal))return;
        char digit=assetPath[Prefix.Length];
        if(digit<'1'||digit>'9')return;

        var pixels=texture.GetPixels32();
        for(int i=0;i<pixels.Length;i++){
            var c=pixels[i];
            // Soft shoulder in sRGB. Leave the deep red core and dry gaps alone.
            if(c.r<=96||c.a==0)continue;
            float high=c.r-96f;
            float red=96f+high/(1f+high/38f);
            float tint=red/c.r*Mathf.Lerp(1f,.70f,Mathf.SmoothStep(0f,1f,high/64f));
            pixels[i]=new Color32((byte)Mathf.RoundToInt(red),(byte)Mathf.RoundToInt(c.g*tint),
                (byte)Mathf.RoundToInt(c.b*tint),c.a);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
    }
}
