using UnityEngine;

namespace Ponyeo {
    internal static class SurgeonRhythmUI {
        const float length=720,first=.14f,stride=.18f,window=.053f;
        static readonly int beatId=Shader.PropertyToID("_Beat"),trackId=Shader.PropertyToID("_Track"),
            directionId=Shader.PropertyToID("_Direction"),lastId=Shader.PropertyToID("_LastDirection");
        static Material display;
        static GUIStyle label;
        static int Direction(char c)=>c switch{'W'=>0,'D'=>1,'S'=>2,_=>3};
        static string Letter(char c)=>c switch{'W'=>"W",'D'=>"D",'S'=>"S",_=>"A"};

        internal static void Draw(float progress,string keys,int hits,bool failed,float feedback){
            if(Event.current.type!=EventType.Repaint||keys==null||keys.Length!=5)return;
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
                DrawGauge(Mathf.Clamp01(progress),keys,Mathf.Clamp(hits,0,5),failed,Mathf.Clamp01(feedback));
            }finally{
                GUI.matrix=matrix;
                GUI.color=color;
                GUI.contentColor=content;
                GUI.enabled=enabled;
            }
        }

        static void DrawGauge(float progress,string keys,int hits,bool failed,float feedback){
            if(!display){
                display=new Material(Resources.Load<Shader>("SurgeonRhythm")){hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild};
                display.SetVector(trackId,new Vector4(length,first,stride,window));
            }
            display.SetVector(beatId,new Vector4(progress,hits,failed?1:0,feedback));
            display.SetVector(directionId,new Vector4(Direction(keys[0]),Direction(keys[1]),Direction(keys[2]),Direction(keys[3])));
            display.SetFloat(lastId,Direction(keys[4]));
            Graphics.DrawTexture(new Rect(-400,-104,800,208),Texture2D.whiteTexture,display);

            label??=new GUIStyle{alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,
                normal={textColor=Color.white},hover={textColor=Color.white}};
            label.font=GameFonts.Current;
            for(int i=hits;i<keys.Length;i++){
                if(failed&&i==hits)continue;
                float beat=first+stride*i;
                bool next=i==hits;
                bool hot=next&&Mathf.Abs(progress-beat)<=window;
                Text((beat-.5f)*length+1.2f,next?2:1,Letter(keys[i]),next?31:26,
                    failed?new Color(.78f,.83f,.86f,.45f):hot?new Color(.1f,.045f,.06f):next?Color.white:new Color(.88f,.93f,.96f));
            }
        }

        static void Text(float x,float y,string value,int size,Color tint){
            label.fontSize=size;
            GUI.contentColor=tint;
            GUI.Label(new Rect(x-130,y-24,260,48),value,label);
        }
    }
}
