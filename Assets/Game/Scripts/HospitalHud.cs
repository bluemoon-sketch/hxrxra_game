using UnityEngine;

namespace Ponyeo {
    // Per-scene IMGUI state. A film-door save can be the first overlay rendered,
    // before the regular centered HUD has initialized its style.
    internal sealed class HospitalHud {
        internal GUIStyle Style {get;private set;}
        internal Rect Bounds {get;private set;}
        Font uiFont;
        float quickSaveUntil;
        Texture2D quickSaveIcon;
        GUIStyle quickSaveLabel;

        internal Texture2D SaveIcon {
            get{
                if(!quickSaveIcon)quickSaveIcon=Resources.Load<Texture2D>("HororaQuickSave");
                return quickSaveIcon;
            }
        }

        internal void Release(){
            if(uiFont)Object.Destroy(uiFont);
        }

        void EnsureStyle(){
            if(Style!=null)return;
            if(!uiFont)uiFont=Font.CreateDynamicFontFromOSFont("Malgun Gothic",20);
            Style=new GUIStyle(GUI.skin.label){font=uiFont,fontSize=18,alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white},hover={textColor=Color.white}};
        }

        static float Scale=>Mathf.Min(Screen.width/1280f,Screen.height/720f);

        internal bool Begin(){
            EnsureStyle();
            // Keep the 1280 x 720 layout centered without stretching text on wider screens.
            float scale=Scale;
            if(scale<=0)return false;
            var offset=new Vector3((Screen.width-1280*scale)*.5f,(Screen.height-720*scale)*.5f,0);
            Bounds=new Rect(-offset.x/scale,-offset.y/scale,Screen.width/scale,Screen.height/scale);
            GUI.matrix=Matrix4x4.TRS(offset,Quaternion.identity,new Vector3(scale,scale,1));
            GUI.color=GUI.contentColor=Color.white;
            return true;
        }

        internal static void Fill(Rect rect,Color tint){
            GUI.color=tint;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;
        }

        internal static void OptionText(Rect area,string text,GUIStyle type,Color color){
            GUI.color=color;
            GUI.Label(area,text,type);
            GUI.color=Color.white;
        }

        internal void ShowQuickSave()=>quickSaveUntil=Time.unscaledTime+2f;

        internal void DrawSequenceSave(){
            if(Time.unscaledTime>=quickSaveUntil||Event.current.type!=EventType.Repaint)return;
            float scale=Scale;
            if(scale<=0)return;
            EnsureStyle();
            var prior=GUI.matrix;
            try{
                GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
                DrawQuickSave(new Rect(0,0,Screen.width/scale,Screen.height/scale));
            }finally{GUI.matrix=prior;}
        }

        internal void DrawQuickSave()=>DrawQuickSave(Bounds);
        void DrawQuickSave(Rect uiBounds){
            float remaining=quickSaveUntil-Time.unscaledTime;
            if(remaining<=0||Event.current.type!=EventType.Repaint)return;
            quickSaveLabel??=new GUIStyle(Style){
                font=Resources.Load<Font>("Pretendard-Medium"),fontSize=18,
                alignment=TextAnchor.MiddleLeft,padding=new RectOffset(),wordWrap=false
            };
            const string message="퀵 세이브중...";
            float alpha=Mathf.Clamp01(remaining/.3f);
            float right=uiBounds.xMax-24,y=uiBounds.yMin+42;
            var label=new Rect(right-135,y-18,108,36);
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(new Rect(label.x-56,y-20,46,40),SaveIcon,ScaleMode.ScaleToFit);
            OptionText(new Rect(label.x+1,label.y+1,label.width,label.height),message,quickSaveLabel,new Color(0,0,0,.9f*alpha));
            OptionText(label,message,quickSaveLabel,new Color(1,1,1,alpha));
            // Clockwise dotted trail, independent of the character icon.
            for(int i=0;i<10;i++){
                float angle=(Time.unscaledTime*1.2f-i*.1f)*2*Mathf.PI;
                float size=4-i*.18f;
                var dot=new Rect(right-10+8*Mathf.Cos(angle)-size/2,y+8*Mathf.Sin(angle)-size/2,size,size);
                var tint=new Color(1,.58f,.67f,alpha*(1-i*.09f));
                GUI.DrawTexture(dot,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,size/2);
            }
        }
    }
}
