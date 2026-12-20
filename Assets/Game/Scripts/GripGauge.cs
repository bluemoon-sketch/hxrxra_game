using UnityEngine;

namespace Ponyeo {
    internal static class GripGauge {
        const int segments=10;
        internal const int RequiredClicks=segments*2;
        static readonly Color rose=new Color32(255,149,145,255);
        static readonly Color ivory=new Color32(255,244,237,255);
        static readonly Color ink=new Color32(10,13,18,244);

        internal static void Draw(float progress,float press){
            if(Event.current.type!=EventType.Repaint)return;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            if(scale<=0)return;
            progress=Mathf.Clamp01(progress);
            press=Mathf.Clamp01(press);
            var matrix=GUI.matrix;
            var color=GUI.color;
            try{
                GUI.color=Color.white;
                GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.width*.5f,Screen.height*.78f,0),
                    Quaternion.identity,new Vector3(scale,scale,1));
                DrawRing(progress,press);
                DrawMouse(press);
            }finally{
                GUI.matrix=matrix;
                GUI.color=color;
            }
        }

        static void Box(float x,float y,float w,float h,Color tint,float radius=0){
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius);
        }

        // Rotate in gauge space before the screen translation and resolution scale.
        static Matrix4x4 Turn(float degrees)=>Matrix4x4.Rotate(Quaternion.AngleAxis(degrees,Vector3.forward));

        static void DrawMouse(float press){
            // A repeating cue before the first click, then immediate feedback on each press.
            float cue=.5f+.5f*Mathf.Sin(Time.unscaledTime*17);
            float pulse=Mathf.Max(press,.36f*cue);
            var hot=Color.Lerp(rose,ivory,pulse);
            var matrix=GUI.matrix;
            var button=matrix*Matrix4x4.Translate(new Vector3(-10,-13,0));
            for(int i=0;i<3;i++){
                GUI.matrix=button*Turn(-72+36*i);
                float y=-18-4*pulse;
                Box(-2.5f,y-1,5,10,ink,2);
                Box(-1.5f,y,3,8,hot,1.5f);
            }
            GUI.matrix=matrix;
            float top=-22+3*press;
            Box(-21,top-2,42,57,ink,20);
            Box(-18,top,36,52,ivory,17);
            Box(-15,top+3,30,46,ink,14);
            GUI.DrawTexture(new Rect(-14,top+4+press,12.5f,18-press),Texture2D.whiteTexture,
                ScaleMode.StretchToFill,true,0,hot,Vector4.zero,new Vector4(12,0,0,0));
            Box(-1,top+1,2,23,ivory);
            Box(-16,top+23,32,2,ivory);
            Box(-3,top+9,6,11,ink,3);
            Box(-1.5f,top+10,3,9,ivory,1.5f);
        }

        static void DrawRing(float progress,float press){
            // The first click cracks the active link. Only the second removes it.
            int clicks=Mathf.RoundToInt(progress*RequiredClicks);
            int broken=clicks/2;
            bool cracked=clicks%2!=0;
            bool freed=broken==segments;
            float fade=freed ? press : 1;
            Box(-54,-54,108,108,new Color(.035f,.022f,.04f,.79f*fade),54);
            var matrix=GUI.matrix;
            for(int i=0;i<segments;i++){
                if(i<broken){
                    GUI.matrix=matrix*Turn(36*i+18);
                    Box(-1,-49,2,4,new Color(.59f,.43f,.46f,.48f*fade));
                    GUI.matrix=matrix;
                    continue;
                }
                Color tint=i==broken ? new Color32(247,102,97,255) : new Color32(187,49,61,255);
                bool split=i==broken&&cracked;
                if(split)tint=Color.Lerp(rose,ivory,.65f*press);
                for(int j=0;j<4;j++){
                    float offset=split ? (j<2 ? -1 : 1) : 0;
                    GUI.matrix=matrix*Turn(36*i+9+6*j+offset*3);
                    Box(-3.5f,-50+offset*(1+press),7,6,tint,1);
                    GUI.matrix=matrix;
                }
            }
            if(cracked||broken==0||press<=0)return;
            // Split the last arc into uneven fragments, driven by the same recoil as the arm.
            float travel=1-press*press;
            for(int j=0;j<5;j++){
                float angle=36*broken-18+(j-2)*(5+5*travel);
                float r=47+travel*(j%2==0 ? 10 : 17);
                GUI.matrix=matrix*Turn(angle);
                Box(-2.5f,-r-2,5,2+3*press,new Color(.93f,.24f,.28f,press),1);
                GUI.matrix=matrix;
            }
            if(freed){
                for(int i=0;i<segments;i++){
                    GUI.matrix=matrix*Turn(36*i+18+travel*9);
                    Box(-1,-51-11*travel,2,5*press,new Color(.79f,.16f,.23f,press));
                    GUI.matrix=matrix;
                }
            }
        }
    }
}
