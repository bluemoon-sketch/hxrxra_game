using UnityEngine;

namespace Ponyeo {
    // Shared imported assets. Never destroy them with a scene or a temporary widget.
    internal static class GameFonts {
        const string Default="Pretendard-Medium";
        static Font standard,japanese,simplified,traditional;
        static Font Load(ref Font font,string path){
            if(!font){
                font=Resources.Load<Font>(path);
                if(!font){
                    Debug.LogError($"Missing bundled font: {path}");
                    if(path!=Default)font=Load(ref standard,Default);
                }
            }
            return font;
        }
        internal static Font Current=>For(GameText.Tag);
        internal static Font For(string tag)=>tag switch{
            "ja"=>Load(ref japanese,"Fonts/NotoSansCJKjp-Medium"),
            "zh-Hans"=>Load(ref simplified,"Fonts/NotoSansCJKsc-Medium"),
            "zh-Hant"=>Load(ref traditional,"Fonts/NotoSansCJKtc-Medium"),
            _=>Load(ref standard,Default)
        };
        internal static bool IsShared(Font font)=>font&&
            (font==standard||font==japanese||font==simplified||font==traditional);
    }
}
