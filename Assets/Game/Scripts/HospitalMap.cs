using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        bool mapOpen;
        Texture2D floorPlan;
        [System.NonSerialized] GUIStyle mapText;

        // Centers of the rooms in Ward1–4.json order, in hospital X/Z metres.
        static readonly Vector2[] roomCenters={
            new(0,12.35f),new(-12,2.5f),new(-12,7.5f),new(-12,13.5f),
            new(-12,20.5f),new(-12,27),new(12,3.75f),new(12,11.25f),
            new(12,21.48f),new(12,27.22f),new(0,22.53f),new(0,27.52f),
            new(-12.1f,38.18f),new(-4.85f,38.18f),new(6.78f,38.18f),new(13,38.18f)
        };
        static readonly string[,] roomNames={
            {"원무과 · 접수실","남자 화장실","여자 화장실","제1진료실","응급실","관리실","약국","조제실",
             "제2진료실","주사실","처치실","간호사 대기실","비상발전기실","린넨 창고","전기실","창고"},
            {"간호 스테이션","남자 화장실","여자 화장실","201호","202호","보호자실","재활실","물리치료실",
             "203호","204호","환자 관찰실","간호사 대기실","배선실","린넨 창고","면회실","유실물실"},
            {"검사 접수실","남자 화장실","여자 화장실","채혈실","영상검사실","의무기록실","검사실","검체 보관실",
             "내시경실","회복실","준비실","간호사 대기실","방송실","기록 창고","연구실","표본실"},
            {"격리 관제실","남자 화장실","여자 화장실","401호","402호","보호실","전실","오염물 보관실",
             "403호","404호","격리 치료실","간호사 대기실","비상 전력실","폐기물 창고","전기실","창고"}
        };

        // Wall centers in the 1127 x 1396 map artwork. Positive Z points up the page.
        static Vector2 PlanPoint(float x,float z)=>new(Mathf.Lerp(138,989,(x+16)/32),Mathf.Lerp(1263,143,z/42));

        void DrawFloorMap(){
            if(Event.current.type!=EventType.Repaint)return;
            if(!floorPlan)floorPlan=Resources.Load<Texture2D>("HospitalPlan");
            mapText??=new GUIStyle(style){
                fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
                padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Overflow
            };
            GUI.color=new Color(.012f,.025f,.038f,.87f);
            GUI.DrawTexture(uiBounds,Texture2D.whiteTexture);
            GUI.color=Color.white;
            var previous=GUI.matrix;
            float scale=Mathf.Min(Screen.width/1127f,Screen.height/1396f)*.96f;
            var start=new Vector2((Screen.width-1127*scale)*.5f,(Screen.height-1396*scale)*.5f);
            GUI.matrix=Matrix4x4.identity;
            GUI.DrawTexture(new Rect(start.x,start.y,1127*scale,1396*scale),floorPlan);
            Color ink=new Color32(16,48,51,255),teal=new Color32(29,91,84,255),rust=new Color32(145,49,24,255);
            void Print(string text,Vector2 point,int size,Color color){
                mapText.fontSize=Mathf.RoundToInt(size*scale);
                GUI.contentColor=color;
                Vector2 p=start+point*scale;
                GUI.Label(new Rect(p.x-220*scale,p.y-32*scale,440*scale,64*scale),text,mapText);
            }
            Print($"명숙 종합병원    /    {level+1}층 안내도",new Vector2(386,88),40,ink);
            Print("32 × 42 m",new Vector2(906,91),27,teal);
            Vector3 world=floors[level].transform.InverseTransformPoint(player.transform.position);
            bool outside=level==0&&world.z<0;
            Vector2 here=PlanPoint(world.x,world.z);
            void Place(string text,Vector2 point,Color color){
                if(!outside&&Mathf.Abs(here.x-point.x)<100&&Mathf.Abs(here.y-point.y)<36)
                    point.y+=here.y>=point.y?-36:36;
                Print(text,point,27,color);
            }
            for(int i=0;i<roomCenters.Length;i++){
                var room=roomCenters[i];
                Place(roomNames[level,i],PlanPoint(room.x,room.y),ink);
            }
            Place("직원 통로",PlanPoint(0,32.2f),teal);
            Place(level==0?"외래 대기":"병동 로비",PlanPoint(0,4.6f),teal);
            if(level<3)Place($"↑ {level+2}층",PlanPoint(1,40),teal);
            Print(level==0?"정문":$"↓ {level}층",new Vector2(564,1301),29,rust);
            Print(outside?"현재 위치   정문 밖":"▲  현재 위치",new Vector2(239,1301),25,rust);
            Print($"{Binding(Key.M)}  /  ESC   닫기",new Vector2(866,1301),25,ink);
            if(!outside){
                GUIUtility.RotateAroundPivot(player.yaw,start+here*scale);
                Print("▲",here,49,Color.white);
                Print("▲",here,38,new Color32(184,39,31,255));
            }
            GUI.matrix=previous;
            GUI.contentColor=Color.white;
        }
    }
}
