using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    // A name may be much longer in Latin characters than on the original Korean badge.
    internal sealed class LocalizedNameTag : MonoBehaviour {
        Text label;
        string source;

        internal static void Attach(Text target,string name){
            target.gameObject.AddComponent<LocalizedNameTag>().Bind(target,name);
        }
        void Bind(Text target,string name){
            label=target;
            source=name;
            label.resizeTextMaxSize=label.fontSize;
            label.resizeTextMinSize=12;
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            label.resizeTextForBestFit=false;
            Refresh();
        }
        void OnEnable(){
            GameText.Changed+=Refresh;
            Refresh();
        }
        void OnDisable()=>GameText.Changed-=Refresh;
        void Refresh(){
            if(!label)return;
            label.font=GameFonts.Current;
            label.text=GameText.T(source);
            label.fontSize=label.resizeTextMaxSize;
            float width=label.preferredWidth;
            if(width>label.rectTransform.rect.width)
                label.fontSize=Mathf.Max(12,Mathf.FloorToInt(label.fontSize*label.rectTransform.rect.width/width));
        }
    }
}
