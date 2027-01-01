#if HORORA_DEMO
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string liveUrl="https://chzzk.naver.com/b54e6349785f789d10edc822c0ef4b89";
        const string youtubeUrl="https://www.youtube.com/@hxrxra";

        int goodbyeLine;
        static readonly (string id,int face)[] goodbye={
            ("demo.fun",ArrivalDialogue.Curious),
            ("demo.release",ArrivalDialogue.Smile),
            ("demo.support",ArrivalDialogue.Laugh)
        };

        Texture2D youtubeMark, chzzkMark;
        // High DPI UI marks in a 32x32 design grid.
        Texture2D ChannelMark(bool youtube){
            var tex=sceneAssets.Own(new Texture2D(128,128,TextureFormat.RGBA32,true));
            tex.wrapMode=TextureWrapMode.Clamp;
            Vector2[] polygon=youtube?
                new Vector2[]{new(13,11),new(22,16),new(13,21)}:
                new Vector2[]{new(14.9f,6.8f),new(20.5f,6.8f),new(18.6f,9.8f),new(24,9.8f),new(16,20.5f),new(24,20.5f),new(24,25.1f),new(7.5f,25.1f),new(15.7f,14.5f),new(9.6f,14.5f)};
            for(int y=0;y<128;y++) for(int x=0;x<128;x++){
                float u=(x+.5f)/4,v=(y+.5f)/4;
                bool fill=false;
                for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++){
                    var a=polygon[i];var b=polygon[j];
                    if((a.y>v)!=(b.y>v) && u<(b.x-a.x)*(v-a.y)/(b.y-a.y)+a.x)fill=!fill;
                }
                if(youtube){
                    float dx=Mathf.Max(0,Mathf.Abs(u-16)-10.4f),dy=Mathf.Max(0,Mathf.Abs(v-16)-5.4f);
                    tex.SetPixel(x,127-y,fill?Color.white:dx*dx+dy*dy<29.16f?new Color32(255,0,51,255):Color.clear);
                }else tex.SetPixel(x,127-y,fill?new Color32(0,255,163,255):Color.clear);
            }
            tex.Apply(true,true);return tex;
        }

        [System.NonSerialized] GUIStyle channelLabel;
        void DrawChannels(){
            if(!youtubeMark)youtubeMark=ChannelMark(true);
            if(!chzzkMark)chzzkMark=ChannelMark(false);
            channelLabel??=new GUIStyle(titleOption){
                fontSize=19,alignment=TextAnchor.MiddleLeft,wordWrap=false,padding=new RectOffset()
            };
            channelLabel.font=GameFonts.Current;
            string live=GameText.Get("demo.live"),youtube=GameText.Get("demo.youtube");
            float Measure(string label){
                menuMeasure.text=label;
                return channelLabel.CalcSize(menuMeasure).x;
            }
            float width=Mathf.Max(194,Mathf.Ceil(Mathf.Max(Measure(live),Measure(youtube)))+76);
            void Channel(float bottom,Texture2D icon,string label,string url){
                var rect=new Rect(uiBounds.xMax-34-width,uiBounds.yMax-bottom-48,width,48);
                bool focus=rect.Contains(Event.current.mousePosition);
                GUI.color=Color.white;
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    new Color(.025f,.035f,.045f,.84f*titleOpacity),0,9);
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    new Color(.94f,.87f,.71f,(focus?.97f:.43f)*titleOpacity),1,9);
                float s=focus?33:30;
                GUI.color=new Color(1,1,1,titleOpacity);
                GUI.DrawTexture(new Rect(rect.x+29-s/2,rect.center.y-s/2,s,s),icon);
                GUI.color=focus?new Color(1,.96f,.86f,titleOpacity):new Color(.93f,.93f,.92f,titleOpacity);
                GUI.Label(new Rect(rect.x+57,rect.y,rect.width-60,rect.height),label,channelLabel);
                GUI.color=Color.white;
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))Application.OpenURL(url);
            }
            Channel(92,chzzkMark,live,liveUrl);
            Channel(34,youtubeMark,youtube,youtubeUrl);
        }

        [System.NonSerialized] GUIStyle creditStyle,hororaNameStyle;
        void DrawCredit(float alpha){
            if(creditStyle==null){
                var serif=sceneAssets.Own(Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman"},32));
                hororaNameStyle=new GUIStyle(endingName){font=serif?serif:DisplayFont,fontSize=22,padding=new RectOffset()};
                creditStyle=new GUIStyle(hororaNameStyle){fontSize=20};
            }
            bool cjk=GameText.Tag is "ja" or "zh-Hans" or "zh-Hant";
            creditStyle.font=cjk?GameFonts.Current:hororaNameStyle.font;
            creditStyle.fontStyle=cjk?FontStyle.Normal:FontStyle.Italic;
            var credit=GameText.Get("demo.credit");
            const string name="HORORA";
            menuMeasure.text=credit;
            float introWidth=Mathf.Ceil(creditStyle.CalcSize(menuMeasure).x)+4;
            menuMeasure.text=name;
            float nameWidth=Mathf.Ceil(hororaNameStyle.CalcSize(menuMeasure).x)+4;
            float half=(introWidth+nameWidth+12)*.5f;
            OptionText(new Rect(640-half,534,introWidth,44),credit,creditStyle,new Color(.98f,.87f,.69f,alpha));
            OptionText(new Rect(640+half-nameWidth,534,nameWidth,44),name,hororaNameStyle,new Color(1,.96f,.86f,alpha));
            for(int side=-1;side<=1;side+=2)
                SafeRect(new Rect(640+side*(half+40)-22,556,44,1),new Color(.93f,.83f,.63f,.5f*alpha));
        }
    }
}
#endif
