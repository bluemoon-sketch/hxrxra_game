using UnityEngine;

namespace Ponyeo {
    // Presentation only. The grab owns the clock, hit tests and lifetime of this overlay.
    internal static class SurgeonRhythmUI {
        const float length=860,window=.053f,halfZone=length*window;
        static readonly Color ink=new Color32(10,15,21,255);
        static readonly Color ivory=new Color32(255,247,231,255);
        static readonly Color rose=new Color32(255,158,151,255);
        static readonly Color mint=new Color32(104,249,207,255);
        static readonly Color red=new Color32(255,73,88,255);
        static readonly Color idle=new Color32(172,191,201,255);
        static GUIStyle label;
        static float X(float t)=>(t-.5f)*length;
        static Color Alpha(Color c,float a){c.a=a;return c;}

        internal static void Draw(float progress,string keys,int hits,bool failed,float feedback){
            if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(keys))return;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            if(scale<=0)return;
            var matrix=GUI.matrix;
            var color=GUI.color;
            var content=GUI.contentColor;
            bool enabled=GUI.enabled;
            try{
                GUI.enabled=true;
                GUI.color=GUI.contentColor=Color.white;
                GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.width*.5f,Screen.height*.80f,0),
                    Quaternion.identity,new Vector3(scale,scale,1));
                label??=new GUIStyle{alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,
                    normal={textColor=Color.white},hover={textColor=Color.white}};
                label.font=GameFonts.Current;
                int count=Mathf.Min(keys.Length,5);
                hits=Mathf.Clamp(hits,0,count);
                progress=Mathf.Clamp01(progress);
                feedback=Mathf.Clamp01(feedback);
                bool perfect=!failed&&hits==count;
                var accent=failed?red:perfect?mint:rose;
                float head=X(progress);

                Box(-453,-100,906,144,Alpha(Color.black,.44f),14);
                Box(-450,-98,900,138,Alpha(ink,.94f),12);
                Box(-430,10,length,4,Alpha(idle,.4f));
                if(progress>0)Box(-430,10,progress*length,4,accent);
                for(int i=0;i<count;i++){
                    float beat=.14f+i*.18f;
                    bool done=i<hits,miss=failed&&i==hits,next=!failed&&i==hits;
                    bool hot=next&&Mathf.Abs(progress-beat)<=window;
                    float flash=i==(failed?hits:hits-1)?feedback:0;
                    var tint=done?mint:miss?red:hot?ivory:next?rose:idle;
                    float x=X(beat);
                    Zone(x,tint,hot,done||miss);
                    Key(x,keys[i],tint,next,hot,done,miss,flash);
                    if(flash>0)Burst(x,miss?red:mint,flash);
                }
                if(!perfect)Scan(head,failed?red:ivory);
                else Perfect(feedback);
            }finally{
                GUI.matrix=matrix;
                GUI.color=color;
                GUI.contentColor=content;
                GUI.enabled=enabled;
            }
        }

        static void Box(float x,float y,float w,float h,Color tint,float radius=0){
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius);
        }

        static void Text(float x,float y,string value,int size,Color tint){
            label.fontSize=size;
            GUI.contentColor=tint;
            GUI.Label(new Rect(x-150,y-22,300,44),value,label);
            GUI.contentColor=Color.white;
        }

        static void Line(float x,float y,float dx,float dy,float width,Color tint){
            float distance=Mathf.Sqrt(dx*dx+dy*dy);
            var prior=GUI.matrix;
            GUI.matrix=prior*Matrix4x4.TRS(new Vector3(x,y,0),
                Quaternion.Euler(0,0,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg),Vector3.one);
            Box(-width*.5f,-width*.5f,distance+width,width,tint,width*.5f);
            GUI.matrix=prior;
        }

        // Both outer edges are on the exact acceptance thresholds, even while the key pulses.
        static void Zone(float x,Color tint,bool hot,bool resolved){
            float left=x-halfZone;
            Box(left,3,2*halfZone,18,ink,3);
            Box(left,3,2*halfZone,18,Alpha(tint,hot?.94f:resolved?.54f:.24f),3);
            Box(left,3,3,18,tint,1);
            Box(x+halfZone-3,3,3,18,tint,1);
            Box(x-1,6,2,12,hot?ink:tint);
        }

        static void Key(float x,char c,Color tint,bool next,bool hot,bool done,bool miss,float flash){
            float y=-33+(done?4*flash:0);
            if(miss)x+=Mathf.Sin(flash*19)*5*flash;
            if(next||flash>0){
                float glow=hot?1:next?.4f:flash;
                Box(x-36,y-29,72,60,Alpha(tint,.16f*glow),10);
                Box(x-32,y-25,64,52,Alpha(tint,.27f*glow),9);
            }
            Box(x-28,y-21,56,46,Alpha(tint,next||miss?1:.72f),7);
            Box(x-26,y-19,52,39,next?tint:Color.Lerp(ink,tint,.12f+.36f*flash),5);
            Text(x,y-1,c switch{'A'=>"A",'D'=>"D",'W'=>"W",'S'=>"S",_=>c.ToString()},27,next?ink:done||miss?tint:ivory);

            float top=-73;
            if(done){
                Line(x-11,top,7,7,5,mint);
                Line(x-4,top+7,16,-16,5,mint);
            }else if(miss){
                Line(x-9,top-9,18,18,5,red);
                Line(x+9,top-9,-18,18,5,red);
            }else{
                var prior=GUI.matrix;
                float angle=c switch{'A'=>-90,'D'=>90,'S'=>180,_=>0};
                GUI.matrix=prior*Matrix4x4.TRS(new Vector3(x,top,0),Quaternion.Euler(0,0,angle),Vector3.one);
                Line(0,-11,0,22,5,tint);
                Line(0,-11,-10,10,5,tint);
                Line(0,-11,10,10,5,tint);
                GUI.matrix=prior;
            }
        }

        static void Scan(float x,Color tint){
            Box(x-10,-4,20,32,Alpha(tint,.15f),6);
            Box(x-4,-5,8,34,ink,3);
            Box(x-2,-5,4,34,tint,2);
            Line(x-5,33,5,-5,3,tint);
            Line(x+5,33,-5,-5,3,tint);
        }

        static void Burst(float x,Color tint,float flash){
            float travel=1-flash*flash;
            for(int i=0;i<8;i++){
                float angle=(i+.5f)*Mathf.PI*.25f;
                float dx=Mathf.Cos(angle),dy=Mathf.Sin(angle);
                float r=32+travel*(i%2==0?29:20);
                Line(x+r*dx,-33+r*dy,dx*10*flash,dy*10*flash,3,Alpha(tint,flash));
            }
        }

        static void Perfect(float flash){
            float travel=1-flash*flash;
            Box(-430,9,length,6,mint,3);
            Box(-430,4-10*travel,length,16+20*travel,Alpha(mint,.34f*flash),6);
            float y=-124+7*flash;
            Box(-126,y-20,252,40,ink,8);
            Text(0,y,"ALL PERFECT",26,Color.Lerp(mint,ivory,flash));
            for(int side=-1;side<=1;side+=2){
                float a=side*116;
                Line(a,y,side*22,0,2,mint);
                Line(a+side*22,y,side*6,-11,2,mint);
                Line(a+side*28,y-11,side*7,20,2,mint);
                Line(a+side*35,y+9,side*6,-9,2,mint);
                Line(a+side*41,y,side*(20+70*travel),0,2,mint);
            }
        }
    }
}
