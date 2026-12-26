using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    // The call display sits on the glass of the 75 x 155 mm Rodin handset.
    public sealed class FlashbackPhone : MonoBehaviour {
        const string path="Flashback/Phone/";
        const float dot=.068f/720;
        const int answerX=-176,answerY=-420,speakerY=-228,endY=-520;
        public Vector3 AnswerPoint=>display.TransformPoint(answerX,answerY,0);
        public Vector3 SpeakerPoint=>display.TransformPoint(0,speakerY,0);
        public Vector3 EndPoint=>display.TransformPoint(0,endY,0);

        enum Glyph { Disc,Ring,Phone,Speaker,Mic,Keypad }
        RectTransform display,incoming,connected;
        RawImage halo,speakerButton,speakerIcon;
        Text status,speakerText;
        Font font;
        Texture2D glyphs;
        float began;
        int elapsed;

        public static FlashbackPhone Create(Transform parent,Texture2D cameraPreview=null){
            var phone=new GameObject("호로라의 스마트폰").AddComponent<FlashbackPhone>();
            phone.transform.SetParent(parent,false);
            var body=Instantiate(Resources.Load<GameObject>(path+"Blush"),phone.transform,false);
            body.GetComponentInChildren<MeshRenderer>().sharedMaterial=Resources.Load<Material>(path+"Rose");
            phone.display=Panel(phone.transform,"OLED");
            phone.display.gameObject.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            phone.display.localScale=Vector3.one*dot;
            phone.display.localPosition=new Vector3(0,0,-.00408f);
            phone.glyphs=Resources.Load<Texture2D>(path+"Glyphs");
            if(cameraPreview){
                Picture(Panel(phone.display,"Camera"),Texture2D.blackTexture);
                Picture(Panel(phone.display,"Viewfinder",0,84,720,480),cameraPreview);
                phone.Icon(phone.display,Glyph.Ring,0,-541,155,Color.white);
                phone.Icon(phone.display,Glyph.Disc,0,-541,127,Color.white);
            }else phone.BuildDisplay();
            return phone;
        }
        public Vector3 ShutterPoint=>display.TransformPoint(0,-541,0);

        static RectTransform Panel(Transform parent,string name,float x=0,float y=0,float w=720,float h=1536){
            var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        static RawImage Picture(RectTransform rect,Texture2D texture){
            var image=rect.gameObject.AddComponent<RawImage>();
            image.texture=texture;
            image.raycastTarget=false;
            return image;
        }
        RawImage Icon(RectTransform parent,Glyph glyph,int x,int y,int size,Color color){
            var icon=Picture(Panel(parent,glyph.ToString(),x,y,size,size),glyphs);
            int tile=(int)glyph;
            // Leave a gutter beside the thin glyphs when sampling smaller mip levels.
            float inset=tile>=2?9:0;
            icon.uvRect=new Rect((tile%4*256+inset)/1024,((1-tile/4)*256+inset)/512,
                                 (256-2*inset)/1024,(256-2*inset)/512);
            icon.color=color;
            return icon;
        }
        Text Caption(RectTransform parent,string value,int x,int y,int size){
            var text=Panel(parent,value,x,y,196,size*1.5f).gameObject.AddComponent<Text>();
            text.font=font;
            text.fontSize=size;
            text.raycastTarget=false;
            text.alignment=TextAnchor.MiddleCenter;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            text.text=GameText.T(value);
            if(GameText.Language!=0){
                if(size>=40)text.rectTransform.sizeDelta=new Vector2(532,size*1.5f);
                text.horizontalOverflow=HorizontalWrapMode.Wrap;
                text.resizeTextForBestFit=true;
                text.resizeTextMinSize=15;
                text.resizeTextMaxSize=size;
            }
            return text;
        }
        void Handset(RectTransform parent,int x,int y,bool accept){
            Icon(parent,Glyph.Disc,x,y,154,accept?new Color(.13f,.78f,.49f):new Color(.96f,.22f,.31f));
            var phone=Icon(parent,Glyph.Phone,x,y,85,Color.white);
            if(!accept)phone.rectTransform.localRotation=Quaternion.Euler(0,0,-135);
        }
        void BuildDisplay(){
            font=GameFonts.Current;
            Picture(Panel(display,"Background",0,0,720,1564),Resources.Load<Texture2D>(path+"Wall"));

            halo=Icon(display,Glyph.Ring,0,365,336,Color.white);
            Icon(display,Glyph.Disc,0,365,320,new Color(.95f,.88f,.96f));
            var photo=Icon(display,Glyph.Disc,0,365,310,new Color(.77f,.71f,.83f));
            photo.gameObject.AddComponent<Mask>();
            Picture(Panel(photo.transform,"포녀",0,-44,376,376),Resources.Load<Texture2D>("Flashback/PonyeoCall"));
            Caption(display,"포녀",0,100,95);
            status=Caption(display,"전화 수신 중",0,-5,43);

            incoming=Panel(display,"Incoming");
            Handset(incoming,answerX,answerY,true);
            Handset(incoming,-answerX,answerY,false);
            Caption(incoming,"받기",answerX,answerY-119,35);
            Caption(incoming,"거절",-answerX,answerY-119,35);

            connected=Panel(display,"Connected");
            var glass=new Color(1,1,1,.20f);
            Icon(connected,Glyph.Disc,-207,speakerY,138,glass);
            Icon(connected,Glyph.Mic,-207,speakerY,70,Color.white);
            Caption(connected,"음소거",-207,speakerY-107,31);
            speakerButton=Icon(connected,Glyph.Disc,0,speakerY,138,glass);
            speakerIcon=Icon(connected,Glyph.Speaker,0,speakerY,76,Color.white);
            speakerText=Caption(connected,"스피커",0,speakerY-107,31);
            Icon(connected,Glyph.Disc,207,speakerY,138,glass);
            Icon(connected,Glyph.Keypad,207,speakerY,68,Color.white);
            Caption(connected,"키패드",207,speakerY-107,31);
            Handset(connected,0,endY,false);
            ScreenOff();
        }

        public void Ring(){
            display.gameObject.SetActive(true);
            incoming.gameObject.SetActive(true);
            connected.gameObject.SetActive(false);
            halo.enabled=true;
            status.text=GameText.T("전화 수신 중");
            began=Time.time;
        }
        public void Answer(){
            incoming.gameObject.SetActive(false);
            connected.gameObject.SetActive(true);
            halo.enabled=false;
            speakerButton.color=new Color(1,1,1,.20f);
            speakerIcon.color=Color.white;
            speakerText.text=GameText.T("스피커");
            status.text="00:00";
            began=Time.time;
            elapsed=0;
        }
        public void Speaker(){
            speakerButton.color=new Color(.85f,1,.94f);
            speakerIcon.color=new Color(.05f,.34f,.31f);
            speakerText.text=GameText.T("스피커 켜짐");
        }
        public void HangUp(){
            halo.enabled=false;
            connected.gameObject.SetActive(false);
            incoming.gameObject.SetActive(false);
            status.text=GameText.T("통화 종료");
        }
        public void ScreenOff()=>display.gameObject.SetActive(false);
        void Update(){
            if(!incoming||!display.gameObject.activeSelf)return;
            float t=Time.time-began;
            if(incoming.gameObject.activeSelf){
                float phase=Mathf.Repeat(t,1.25f)/1.25f;
                halo.rectTransform.localScale=Vector3.one*(1+phase*.48f);
                halo.color=new Color(1,1,1,.75f*(1-phase));
            }else if(connected.gameObject.activeSelf&&(int)t!=elapsed){
                elapsed=(int)t;
                status.text=$"{elapsed/60:00}:{elapsed%60:00}";
            }
        }
    }
}
