using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public GameObject mapPickup,mapSparkle;
        public bool HasMap {get;private set;}
        bool mapOpen,nearMap;
        float mapNoticeUntil;
        const string mapKey=checkpoint+".map";

        void RefreshMapPickup(){
            nearMap=false;
            mapPickup.SetActive(!HasMap);
            mapSparkle.SetActive(Entered&&!HasMap);
        }

        public bool TryMapPickup(bool use){
            nearMap=false;
            if(!Entered||HasMap||level!=0||BlockInput||player.Busy||!mapPickup.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.25f;
            var to=mapPickup.transform.position+Vector3.up*.055f;
            var delta=to-from;
            if(delta.sqrMagnitude>1.25f*1.25f||player.transform.position.z>to.z||
                Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f||
                Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))return false;
            nearMap=!use;
            if(use)StartCoroutine(PickUpMap());
            return true;
        }

        float mapReach,mapGrip,mapLift,mapStow;
        Vector3 paperRest;
        Quaternion paperRotation;

        void PoseMapPickup(){
            var body=player.transform;
            chest.rotation=Quaternion.AngleAxis(14*mapReach*(1-mapLift),body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(mapReach*(17-8*mapLift),body.right)*head.rotation;
            player.leftShoulder.rotation=Quaternion.AngleAxis(44*mapReach,body.right)*player.leftShoulder.rotation;

            // Pinch the near edge with the thumb below the sheet and the fingers above.
            var edge=new Vector3(.058f,.006f,-.132f);
            var tilt=Quaternion.Slerp(paperRotation,Quaternion.Euler(-46,-9,-4),mapLift);
            var grip=Vector3.Lerp(paperRest+paperRotation*edge,body.TransformPoint(.12f,1.21f,.27f),mapLift);
            grip=Vector3.Lerp(grip,body.TransformPoint(.17f,.98f,.16f),mapStow);
            var palm=Quaternion.LookRotation(tilt*Vector3.forward,tilt*Vector3.left);
            var offset=palm*new Vector3(.024f,0,-.079f);
            var fingers=(index.position+little.position)*.5f-hand.position;
            var basis=Quaternion.LookRotation(fingers,index.position-little.position);
            float arc=Mathf.Sin(mapReach*Mathf.PI);
            PoseRightArm(Vector3.Lerp(hand.position,grip+offset,mapReach)+Vector3.up*(.21f*arc*(1-mapStow)),
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,mapReach),
                body.TransformDirection(.72f,-1,-.25f));
            AlignRightWrist(arc,mapReach);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                var curl=Quaternion.Slerp(Quaternion.identity,player.closedGrip[i],(i>=8?.68f:.21f)*mapGrip);
                finger.localRotation=Quaternion.Slerp(finger.localRotation,curl,mapReach);
            }
            if(mapLift>0&&!HasMap)
                mapPickup.transform.SetPositionAndRotation(hand.position-offset-tilt*edge,tilt);
        }

        IEnumerator PickUpMap(){
            InSequence=true;
            mapSparkle.SetActive(false);
            var paper=mapPickup.transform;
            paperRest=paper.position;
            paperRotation=paper.rotation;
            var body=player.transform;
            var start=body.position;
            var facing=body.rotation;
            var stand=paperRest+new Vector3(-.05f,0,-.54f);
            stand.y=counter03.y;
            var view=player.view;
            var cam=view.transform;
            var from=cam.position;
            var look=cam.rotation;
            float wide=view.fieldOfView;
            var close=stand+new Vector3(.73f,1.55f,.035f);
            var focus=stand+new Vector3(.09f,1.18f,.36f);
            float lamp=phoneLamp.intensity,beam=player.flashlight.intensity;
            phoneLamp.enabled=true;
            player.SetPlayerVisible(true);
            player.ShowEquipment(false);
            player.SetCrouch(false);
            float distance=Vector3.Distance(start,stand);
            float step=Mathf.Max(.32f,distance/1.6f);
            if(distance>.08f){
                player.Animate("Walk",.08f);
                player.animationPlayer["Walk"].speed=distance/step/1.125f;
            }
            void Frame(float u){
                // Arc behind her when approaching the counter from the opposite side.
                cam.position=Vector3.Lerp(from,close,u)+Vector3.back*(Mathf.Max(0,start.x-from.x)*4*u*(1-u));
                var aim=from+look*Vector3.forward*Vector3.Distance(from,start+Vector3.up*1.35f);
                cam.LookAt(Vector3.Lerp(aim,focus,u));
                view.fieldOfView=Mathf.Lerp(wide,47,u);
                phoneLamp.intensity=.96f*u;
                player.flashlight.intensity=beam*(1-u);
            }
            for(float t=0;t<step;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/step);
                body.SetPositionAndRotation(Vector3.Lerp(start,stand,u),Quaternion.Slerp(facing,Quaternion.identity,u));
                Frame(u);
                yield return null;
            }
            body.SetPositionAndRotation(stand,Quaternion.identity);
            player.Animate("Idle",.12f);
            Frame(1);
            // Reach, pinch, lift into view, then draw the guide in to put it away.
            for(float t=0;t<1.5f;t+=Time.deltaTime){
                mapReach=Mathf.SmoothStep(0,1,t/.52f);
                mapGrip=Mathf.SmoothStep(0,1,(t-.45f)/.16f);
                mapLift=Mathf.SmoothStep(0,1,(t-.61f)/.42f);
                mapStow=Mathf.SmoothStep(0,1,(t-1.24f)/.26f);
                yield return null;
            }
            HasMap=true;
            RefreshMapPickup();
            paper.SetPositionAndRotation(paperRest,paperRotation);
            if(ReadControls){PlayerPrefs.SetInt(mapKey,1);PlayerPrefs.Save();}
            float yaw=player.yaw,pitch=player.pitch;
            player.Teleport(stand);
            player.yaw=yaw;player.pitch=pitch;
            player.ShowEquipment(false);
            view.fieldOfView=wide;
            player.PlaceCamera(1);
            from=cam.position;look=cam.rotation;start=stand;
            player.SetPlayerVisible(true);
            for(float t=0;t<.32f;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/.32f);
                mapReach=mapGrip=1-u;
                body.rotation=Quaternion.Slerp(Quaternion.identity,facing,u);
                Frame(1-u);
                yield return null;
            }
            mapReach=mapGrip=mapLift=mapStow=0;
            body.rotation=facing;
            phoneLamp.enabled=false;
            phoneLamp.intensity=lamp;
            player.flashlight.intensity=beam;
            player.flashlight.enabled=player.lightOn;
            player.ShowEquipment(true);
            view.fieldOfView=wide;
            player.PlaceCamera(1);
            opening.Begin(player,ArrivalDialogue.Scene.MapPickup);
            while(opening.BlocksInput)yield return null;
            mapNoticeUntil=Time.time+2.6f;
            InSequence=false;
        }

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
            if(level==0&&PharmacyBroken){
                var location=pharmacy.transform.localPosition;
                var center=start+PlanPoint(location.x,location.z)*scale;
                var red=new Color32(199,21,28,255);
                void Stroke(float angle,float width,float length){
                    var saved=GUI.matrix;
                    GUIUtility.RotateAroundPivot(angle,center);
                    GUI.DrawTexture(new Rect(center.x-width*scale*.5f,center.y-length*scale*.5f,width*scale,length*scale),Texture2D.whiteTexture);
                    GUI.matrix=saved;
                }
                GUI.color=red;
                Stroke(0,10,pharmacy.span*26.67f);
                Stroke(45,7,46);Stroke(-45,7,46);
                GUI.color=Color.white;
            }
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
