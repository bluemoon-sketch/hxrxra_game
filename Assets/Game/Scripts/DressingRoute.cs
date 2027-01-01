using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const float mapDelay=2.5f;
        float ctStay;
        double ctAway;
        bool ctReminded,autoDressingMap;
        bool DressingRoutePending=>level==1&&!progress.dressingRouteShown&&releasedDoors.Contains(DoorId.DressingNorth);

        // Only count time in free play. Inspecting the key, dialogue and menus all suspend it.
        bool CheckDressingRoute(){
            if(!DressingRoutePending||!Entered||Hidden||FlowerGame||player.hp<=0)return false;
            if(CTGlass.InRoom(player.transform.position)){
                ctAway=0;
                if(ctReminded)return false;
                ctStay+=Time.deltaTime;
                if(ctStay<5||player.Busy||EatingCheese)return false;
                ctReminded=true;
                opening.Begin(player,ArrivalDialogue.Scene.LeaveCT);
                return true;
            }
            ctReminded=true;
            ctAway+=Time.deltaTime;
            if(ctAway<mapDelay||EatingCheese||Down(Key.M))return false;
            TakePrintedMap();
            OpenFloorMap(true);
            return true;
        }

        // Pausing the floor map stops the simulation. Keep the ink and the dialogue on the same UI clock.
        static readonly (string text,int face,float delay)[] dressingLines={
            ("엘리베이터 쪽으로 가려면,\n제2내시경실에서 정형외과를 거쳐서 가야 해.",ArrivalDialogue.Serious,1.8f),
            ("그런데, 정형외과 입구는 막혀 있었어. 열쇠가 필요해.",ArrivalDialogue.Worried,1f),
            ("그리고 방금 얻은 건 탈의실 열쇠야.",ArrivalDialogue.Curious,0),
            ("탈의실을 통해 이쪽을 조사할 수 있어.",ArrivalDialogue.Smile,.5f),
            ("여기로 가려면, 아까 막았던 내시경 회복실 입구를\n통해서 가야 해.",ArrivalDialogue.Serious,.7f),
            ("제1내시경실 입구를 치우러 가보자...!",ArrivalDialogue.Smile,0)
        };
        int dressingLine=-1;
        float dressingAt;
        float DressingLineTime=>Time.unscaledTime-dressingAt;
        bool BlinkScopeCross=>dressingLine==5||dressingLine==4&&DressingLineTime>=0;

        IEnumerator BeginDressingRoute(bool automatic){
            // Let the dialogue own input until the map is actually visible.
            opening.Begin(player,ArrivalDialogue.Scene.PlanRoute);
            while(opening.Active)yield return null;
            forcedClinicMap=true;
            autoDressingMap=automatic;
            dressingLine=0;
            dressingAt=Time.unscaledTime+dressingLines[0].delay;
        }

        void AdvanceDressingRoute(){
            if(++dressingLine<dressingLines.Length){
                dressingAt=Time.unscaledTime+dressingLines[dressingLine].delay;
                return;
            }
            dressingLine=-1;
            forcedClinicMap=false;
            progress.dressingRouteShown=true;
            MarkProgressChanged();
            // A map opened by hand belongs to the player, including one opened through the bag.
            if(autoDressingMap){
                mapOpen=false;
                resumeFrame=Time.frameCount;
                Resume(false);
            }
        }

        // Follow the north and south orthopaedics doors around the blocked east corridor.
        static readonly Vector2[] liftRoute={
            PlanPoint(2.5f,26.4f),PlanPoint(4.6f,26.4f),PlanPoint(4.6f,27.7f),
            PlanPoint(9.45f,27.7f),PlanPoint(9.45f,22.2f),
            PlanPoint(6.75f,22.2f),PlanPoint(6.75f,16.75f),PlanPoint(12.5f,16.75f)
        };

        void DrawDressingRoute(Vector2 start,float scale){
            float time=DressingLineTime;
            float pulse=.5f+.5f*Mathf.Cos(Time.unscaledTime*7f);
            void Box(Rect rect,Color color,float border=0,float radius=0){
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,border*scale,radius*scale);
            }
            void Dot(Vector2 p,float r,Color c){
                float size=r*scale;
                Box(new Rect(p.x-size,p.y-size,2*size,2*size),c,0,r);
            }

            if(dressingLine<3||dressingLine==3&&time<0){
                if(dressingLine==0&&time<0)return;
                var ink=new Color(.77f,.088f,.046f);
                Vector2 Trace(float width,Color color){
                    float reach=orthoMap?orthoInk:dressingLine==0?time*520:float.PositiveInfinity;
                    int first=orthoMap?3:0;
                    var tip=start+liftRoute[first]*scale;
                    float edge=width*scale;
                    for(int i=first+1;i<liftRoute.Length&&reach>0;i++){
                        var delta=liftRoute[i]-liftRoute[i-1];
                        float length=delta.magnitude;
                        var end=tip+delta*scale*Mathf.Min(1,reach/length);
                        Box(Rect.MinMaxRect(Mathf.Min(tip.x,end.x)-edge,Mathf.Min(tip.y,end.y)-edge,
                            Mathf.Max(tip.x,end.x)+edge,Mathf.Max(tip.y,end.y)+edge),color,0,width);
                        tip=end;
                        reach-=length;
                    }
                    return tip;
                }
                Trace(10,new Color(1,.9f,.59f,.85f));
                var tip=Trace(5,ink);
                Dot(tip,24+9*pulse,new Color(1,.19f,.03f,.3f));
                Dot(tip,14,ink);
                Dot(tip,7,Color.white);
            }else if(dressingLine==3||dressingLine==4&&time<-.2f){
                clinics??=JsonUtility.FromJson<ClinicPlan>(outpatientPlan.text);
                foreach(var room in clinics.rooms){
                    if(room.name is not ("탈의실" or "채혈실" or "처치실" or "폐기능검사실" or "남자 화장실" or "여자 화장실"))continue;
                    var a=start+PlanPoint(room.left,room.top)*scale;
                    var b=start+PlanPoint(room.right,room.bottom)*scale;
                    float pad=7*scale;
                    var rect=Rect.MinMaxRect(a.x+pad,a.y+pad,b.x-pad,b.y-pad);
                    Box(rect,new Color(1,.6f,.04f,.03f+.16f*pulse),0,10);
                    Box(rect,new Color(.9f,.25f,.02f,.2f+.8f*pulse),8,10);
                }
            }else if(BlinkScopeCross){
                var door=scopeOne.transform.localPosition;
                var pivot=start+PlanPoint(door.x,door.z)*scale;
                Dot(pivot,43+12*pulse,new Color(1,.23f,.08f,.08f+.21f*pulse));
                float radius=(32+8*pulse)*scale;
                GUI.color=new Color(1,1,1,.14f+.86f*pulse);
                GUI.DrawTexture(new Rect(pivot.x-radius,pivot.y-radius,2*radius,2*radius),MapInk.Cross);
                GUI.color=Color.white;
            }
        }
    }
}
