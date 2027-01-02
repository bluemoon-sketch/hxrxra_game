using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public GameObject mapPickup,mapSparkle;
        public bool HasMap {get;private set;}
        internal bool HasSecondFloorMap=>progress.secondFloorMap;
        bool CanViewMap=>level==1?HasSecondFloorMap:HasMap;
        bool mapOpen;
        const string firstFloorMapName="명숙 병원 1F 약도";

        // Use the map's world size and height even on tilted cards and scaled props.
        GameObject PickupSparkle(Transform parent,Vector3 surface,bool active=true){
            var source=mapSparkle.transform;
            var glow=Instantiate(mapSparkle,surface+Vector3.up*source.localPosition.y,Quaternion.identity);
            glow.transform.localScale=source.lossyScale;
            glow.transform.SetParent(parent,true);
            glow.SetActive(active);
            return glow;
        }

        void RefreshMapPickup(){
            mapPickup.SetActive(!HasMap);
            mapSparkle.SetActive(Entered&&!HasMap);
        }

        Renderer printedMap;
        GameObject printedMapSparkle;
        Transform MapTarget=>level==1?printedMap.transform:mapPickup.transform;

        internal void BindPrintedMap(Renderer sheet){
            printedMap=sheet;
            sheet.sharedMaterial=badgePrint;
            var ink=new MaterialPropertyBlock();
            ink.SetTexture("_BaseMap",SecondFloorPlan);
            ink.SetFloat("_Smoothness",.07f);
            sheet.SetPropertyBlock(ink);
        }

        internal void RevealPrintedMap(){
            // Old saves may have cleared neurology without triggering the spider.
            if(!printedMap||printedMapSparkle||(!neuroSeen&&neuroSave>=0))return;
            printedMapSparkle=PickupSparkle(printedMap.transform,printedMap.bounds.center);
        }

        bool TryPrintedMap(bool use){
            if(!printedMapSparkle||!printedMapSparkle.activeInHierarchy||!player.lightOn)return false;
            var target=printedMap.bounds.center+Vector3.up*.04f;
            var from=player.transform.position;
            if((target-from).sqrMagnitude>1.55f*1.55f||
                Physics.Linecast(from+Vector3.up*1.2f,target,1,QueryTriggerInteraction.Ignore))return false;
            if(use)TakePrintedMap();
            return true;
        }

        void TakePrintedMap(){
            if(HasSecondFloorMap)return;
            progress.secondFloorMap=true;
            if(printedMap)printedMap.gameObject.SetActive(false);
            PlayItemPickup(ItemView.Map);
            MarkProgressChanged();
        }

        public bool TryMapPickup(bool use){
            if(!Entered||CanViewMap||BlockInput||player.Busy)return false;
            if(level==1)return TryPrintedMap(use);
            if(level!=0||!mapPickup.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.25f;
            var to=mapPickup.transform.position+Vector3.up*.055f;
            var delta=to-from;
            if(delta.sqrMagnitude>1.25f*1.25f||player.transform.position.z>to.z||
                Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f||
                Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))return false;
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
            PlayItemPickup(ItemView.Map);
            RefreshMapPickup();
            paper.SetPositionAndRotation(paperRest,paperRotation);
            if(ReadControls){progress.map=1;MarkProgressChanged();}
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
            InSequence=false;
        }

        Texture2D floorPlan,outpatientMap,mapElevator;
        // A cached Unity texture can lose its native object while the C# reference survives.
        static Texture2D LoadPlan(ref Texture2D plan,string path){
            if(!plan)plan=Resources.Load<Texture2D>(path);
            return plan;
        }
        Texture2D SecondFloorPlan=>localizedPrint.Read(LoadPlan(ref outpatientMap,"HospitalPlan2"));
        Texture2D CurrentPlan=>level==1?SecondFloorPlan:LoadPlan(ref floorPlan,"HospitalPlan");
        public TextAsset outpatientPlan;
        [System.Serializable] class ClinicPlan {public ClinicRoom[] rooms;public ClinicPortal[] doors;}
        [System.Serializable] class ClinicPortal {public float x,z,width;}
        [System.Serializable] class ClinicRoom {
            public string name;
            public float left,bottom,right,top;
        }
        // Rebuild from outpatientPlan instead of restoring an empty plan on script reload.
        [System.NonSerialized] ClinicPlan clinics;
        [System.NonSerialized] GUIStyle mapText;

        // Indices are persisted in hallKey. Keep existing bits in place.
        const float passageSouth=19.78f,passageNorth=25.11f;
        const int eastLobbyBlock=0,treatmentBlock=3,staffBlock=5,northRecords=6,westScreen=7,southBed=8,orthoBlock=9,lungBlock=10;
        const int firstFloorBlockMask=(1<<northRecords)-1;
        static readonly (int floor,float x,float z,float span,bool across)[] hallBlocks={
            (0,6.35f,14.408f,3.3f,false),(0,-6.35f,15.086f,3.3f,false),(0,-6.35f,24.692f,3.3f,false),
            (0,6.35f,passageSouth,3.3f,false),(0,6.35f,passageNorth,3.3f,false),(0,4.15f,32.175f,4.35f,true),
            (1,-3.22f,33.65f,3.7f,true),(1,-6.75f,26f,3.5f,false),(1,2.92f,16.75f,3.5f,true),
            (1,6.75f,24.55f,3.5f,false),(1,-6.25f,14.42f,3.5f,false)
        };
        BoxCollider lungBedBarrier,southBedBarrier;

        // Test the whole barrier, including the cart end, regardless of which way
        // Horora is facing or how wide her weapon sweep is.
        internal BoxCollider BedBetween(Vector3 from,Vector3 to){
            bool Crosses(BoxCollider bed){
                if(!bed||!bed.enabled||!bed.gameObject.activeInHierarchy)return false;
                var a=bed.transform.InverseTransformPoint(from);
                var b=bed.transform.InverseTransformPoint(to);
                if(a.z*b.z>=0)return false;
                float x=Mathf.Lerp(a.x,b.x,a.z/(a.z-b.z));
                return Mathf.Abs(x-bed.center.x)<=bed.size.x*.5f;
            }
            if(Crosses(lungBedBarrier))return lungBedBarrier;
            return Crosses(southBedBarrier)?southBedBarrier:null;
        }

        // Local X crosses the hall, local +Z follows it. Floor 1 props already have
        // their materials and mesh variants set up, with collision stored separately.
        void PrepareClinicPassages(){
            var source=floors[0].transform;
            var floor=floors[1].transform;
            Transform Seal(int index,string name,float depth){
                var site=hallBlocks[index];
                var group=new GameObject(name).transform;
                group.SetParent(floor,false);
                group.localPosition=new Vector3(site.x,0,site.z);
                if(site.across)group.localRotation=Quaternion.Euler(0,90,0);
                var barrier=group.gameObject.AddComponent<BoxCollider>();
                barrier.center=Vector3.up*1.84f;
                barrier.size=new Vector3(site.span+.02f,3.76f,depth);
                return group;
            }
            Transform Place(Transform parent,string model,float x,float z,float angle,float width=1){
                var item=Instantiate(source.Find(model),parent,false);
                item.localPosition=new Vector3(x,.002f,z);
                item.localRotation=Quaternion.Euler(0,angle,0);
                item.localScale=new Vector3(width,1,1);
                item.gameObject.SetActive(true);
                return item;
            }

            // Face the filing shelves toward the stairs.
            var north=Seal(northRecords,"2F - Records and supplies",.84f);
            Place(north,"SupplyRack",.708f,0,180,.965f);
            Place(north,"Files",-1.027f,0,178,.82f);

            // Between CT and ultrasound. Keep the approaches to both doors clear.
            var west=Seal(westScreen,"2F - Imaging screens",1.07f);
            Place(west,"FoldingScreen",0,0,177,1.095f);
            var chair=Place(west,"Wheelchair",.51f,-.95f,121);
            var body=chair.gameObject.AddComponent<BoxCollider>();
            body.center=Vector3.up*.54f;
            body.size=new Vector3(.78f,1.08f,1.09f);
            WardProp.Place(west,"DressingCart",new Vector3(-.64f,.002f,-.96f),-11,1,true,new Vector3(.95f,1,.95f));

            // The two orthopedics entries form the only bypass, even after the fight.
            var east=Seal(orthoBlock,"2F - Orthopedics records",1.02f);
            Place(east,"Files",-.874f,-.09f,180,.84f);
            Place(east,"SupplyRack",.785f,.045f,-3,.88f);
            var cart=Place(east,"LinenCart",-.87f,.63f,7).gameObject.AddComponent<BoxCollider>();
            cart.center=Vector3.up*.86f;
            cart.size=new Vector3(.72f,1.72f,.72f);

            // Between the old pulmonary doorway and the new changing-room bypass.
            var lung=Seal(lungBlock,"2F - Abandoned transport",.97f);
            lungBedBarrier=lung.GetComponent<BoxCollider>();
            Place(lung,"WardBed",.46f,0,-91);
            Place(lung,"LinenCart",-1.15f,0,177);
            Stand(lung,-.86f,-.74f);

            // Across the link from recovery to the lift, clear of the south exit.
            var south=Seal(southBed,"2F - Stranded bed",1.14f);
            southBedBarrier=south.GetComponent<BoxCollider>();
            Place(south,"WardBed",-.51f,0,88);
            Place(south,"LinenCart",1.13f,.08f,-6);
            Stand(south,.65f,-.85f);
            void Stand(Transform parent,float x,float z){
                var stand=Place(parent,"IVStand",x,z,0).gameObject.AddComponent<BoxCollider>();
                stand.center=Vector3.up*1.025f;
                stand.size=new Vector3(.46f,2.05f,.46f);
            }
            WardProp.Place(south,"LinenShelves",new Vector3(-.78f,.002f,.96f),180,1,true,Vector3.one);
            WardProp.Place(south,"LinenQuilts",new Vector3(.79f,.002f,.96f),177,1,true,Vector3.one);
        }

        void PrepareEastPassage(Transform floor){
            // Always present, including before the map is picked up and after a checkpoint.
            void Obstruction(string label,float z,float depth){
                var root=new GameObject(label).transform;
                root.SetParent(floor,false);
                root.localPosition=new Vector3(6.35f,0,z);
                var box=root.gameObject.AddComponent<BoxCollider>();
                box.center=Vector3.up*1.84f;
                box.size=new Vector3(3.31f,3.76f,depth);
            }
            Transform Place(string name,float x,float z,float yaw){
                var source=floor.Find(name);
                var prop=Instantiate(source,floor,false);
                prop.name="Passage "+name;
                prop.localPosition=new Vector3(x,.002f,z);
                prop.localRotation=Quaternion.Euler(0,yaw,0);
                return prop;
            }
            // Leave both side doors free to swing. The pillar occupies the SE corner.
            Obstruction("Treatment supplies",passageSouth,.68f);
            Place("SupplyRack",5.94f,19.73f,2);
            Place("IVStand",7.52f,19.87f,0);
            var cart=Place("LinenCart",6.63f,18.94f,-8).gameObject.AddComponent<BoxCollider>();
            cart.size=new Vector3(.7f,1.72f,.7f);
            cart.center=Vector3.up*.86f;
            Obstruction("Evacuation screens",passageNorth,1.88f);
            Place("FoldingScreen",6.35f,25.53f,180);
            Place("LobbyBench",6.43f,24.56f,2);

            // A double bank of records closes the staff hall, leaving the east route clear.
            var staff=hallBlocks[staffBlock];
            var block=new GameObject("Staff corridor records").transform;
            block.SetParent(floor,false);
            block.localPosition=new Vector3(staff.x,1.84f,staff.z);
            block.gameObject.AddComponent<BoxCollider>().size=new Vector3(.82f,3.76f,4.36f);
            Place("SupplyRack",staff.x,31.14f,90);
            Place("SupplyRack",staff.x,33.21f,-90);
            // The previous east patrol point is now behind a floor-to-ceiling obstruction.
            foreach(var monster in floor.GetComponentsInChildren<WardMonster>(true)){
                if(monster.voice!=WardVoice.WardPatient||monster.showcase)continue;
                var turn=floor.TransformPoint(2.72f,.012f,32.16f);
                var west=floor.TransformPoint(-6.24f,.012f,32.16f);
                monster.patrol=new[]{west,floor.TransformPoint(-6.24f,.012f,26.57f),west,turn};
            }
        }

        bool clinicCross;
        void MarkClinicBlocked(bool marked){
            if(clinicCross==marked)return;
            clinicCross=marked;
            if(ReadControls){progress.clinicCross=marked?1:0;MarkProgressChanged();}
        }
        int knownHallBlocks;
        void RestoreMap(HospitalEntry entry){
            clinicCross=entry.Value(progress.clinicCross)==1;
            // Only the three original obstructions are known at the emergency skip.
            knownHallBlocks=entry.FirstFloorComplete?firstFloorBlockMask:entry.Value(progress.knownHallBlocks,0b111);
            knownRoomMarks=entry.Value(progress.roomMarks);
            washroomVisit=(WashroomVisit)entry.Value(progress.washrooms,(int)WashroomVisit.MenVisited);
        }

        void CheckHallBlocks(){
            if(level<0||level>1||!Entered||BlockInput)return;
            var floor=floors[level].transform;
            var cam=player.view;
            bool Visible(Vector3 point){
                var v=cam.WorldToViewportPoint(point);
                if(v.z<cam.nearClipPlane||v.z>cam.farClipPlane||v.x<=0||v.x>=1||v.y<=0||v.y>=1)return false;
                // The furniture's own box encloses the sample. A nearer door or wall hides it.
                return !Physics.Linecast(cam.transform.position,point,out var hit,1,QueryTriggerInteraction.Ignore)||
                    hit.collider.bounds.Contains(point);
            }
            int before=knownHallBlocks;
            for(int i=0;i<hallBlocks.Length;i++){
                int bit=1<<i;
                var block=hallBlocks[i];
                if(block.floor!=level||(knownHallBlocks&bit)!=0)continue;
                // Probe the furniture, not the invisible ceiling-height navigation seal.
                var center=floor.TransformPoint(block.x,0,block.z);
                var width=(block.across?floor.forward:floor.right)*block.span;
                bool bed=i==lungBlock||i==southBed;
                float top=bed ? .98f : 1.62f;
                bool Seen(float offset,float height)=>Visible(center+width*offset+floor.up*height);
                // Some rows have a rack or cart in front of the barrier marked on the map.
                bool FrontRow()=>i switch{
                    eastLobbyBlock=>Visible(floor.TransformPoint(5.82f,1.62f,15.53f))||
                                    Visible(floor.TransformPoint(7.38f,1.62f,15.53f)),
                    treatmentBlock=>Visible(floor.TransformPoint(6.63f,1.34f,18.94f)),
                    northRecords=>Visible(floor.TransformPoint(-1.98f,1.98f,33.02f))||Seen(.4f,1.83f),
                    _=>false
                };
                if(Seen(0,bed ? .84f : 1.24f)||Seen(-.36f,.86f)||Seen(.36f,.86f)||
                   Seen(-.22f,top)||Seen(.22f,top)||FrontRow())knownHallBlocks|=bit;
            }
            if(before!=knownHallBlocks&&ReadControls){
                progress.knownHallBlocks=knownHallBlocks;
                MarkProgressChanged();
            }
        }

        int knownRoomMarks;
        readonly System.Collections.Generic.List<(int bit,Transform mark,int glyph,Vector2 label,Vector2 offset)> roomMarks=new();

        void MountRoomMark(HospitalDoor door,GameObject room,int glyph,Vector2 label,Vector2 offset){
            var mark=room.transform.Find("Blood"+glyph);
            door.MountMark(mark);
            // Persist by glyph, independent of visit order or the order in the note.
            roomMarks.Add((1<<glyph,mark,glyph,label,offset));
        }

        void FindRoomMark(){
            if(level!=1||!CanViewMap||!Entered||BlockInput||(!symbolsPhoto&&!records.Contains(RecordId.RoomOrder)))return;
            var cam=player.view;
            var eye=cam.transform.position;
            var reach=player.transform.position+Vector3.up*1.2f;
            foreach(var entry in roomMarks){
                var mark=entry.mark;
                if((knownRoomMarks&entry.bit)!=0||!mark||!mark.gameObject.activeInHierarchy)continue;
                // The photograph can precede the map. Allow recording the crescent on return.
                if(entry.glyph==7&&!symbolsPhoto)continue;
                // Either leaf and the opening share one target. A detached mark still needs direct aim.
                bool selectedDoor=focus.kind==FocusKind.Door&&mark.IsChildOf(focus.root);
                if(!selectedDoor&&(mark.position-reach).sqrMagnitude>1.65f*1.65f)continue;
                // Check the moving leaf, not the doorway, from both Horora and her camera.
                if(Vector3.Dot(mark.position-reach,mark.forward)<=0)continue;
                var ray=mark.position-eye;
                if(Vector3.Dot(ray.normalized,mark.forward)<(selectedDoor?.05f:.22f))continue;
                var v=cam.WorldToViewportPoint(mark.position);
                if(v.z<cam.nearClipPlane||v.z>cam.farClipPlane||v.x<=0||v.x>=1||v.y<=0||v.y>=1)continue;
                // The leaf's own collider extends slightly past the painted surface.
                bool Blocked(Vector3 from)=>Physics.Linecast(from,mark.position,out var hit,1,QueryTriggerInteraction.Ignore)&&
                    hit.transform!=mark.parent;
                if(Blocked(eye)||Blocked(reach))continue;
                if(selectedDoor){
                    focus=new Focus{kind=FocusKind.RoomMark,root=mark,mesh=FocusModel(mark,FocusKind.RoomMark).mesh,index=entry.glyph,score=focus.score};
                    canOpen=canClose=false;
                    return;
                }
                Offer(FocusKind.RoomMark,mark,entry.glyph);
            }
        }

        MapInk.Sketch sketch;
        IEnumerator SketchRoomMark(int glyph){
            int bit=1<<glyph;
            if(!CanViewMap||sketch!=null||(knownRoomMarks&bit)!=0)yield break;
            // The crescent is nested inside the phone scene. Later sketches start from gameplay.
            bool nested=InSequence;
            float speed=Time.timeScale;
            const float inkStart=.42f,inkDuration=.87f;
            var pen=Resources.Load<AudioClip>("Foley/MapPen");
            sketch=new MapInk.Sketch(glyph);
            InSequence=true;
            Time.timeScale=0;
            try{
                for(float t=0;t<2.1f;t+=Mathf.Min(Time.unscaledDeltaTime,.06f)){
                    if(t>=inkStart&&pen){
                        cues.PlayOneShot(pen,.32f);
                        pen=null;
                    }
                    sketch.Advance((t-inkStart)/inkDuration);
                    yield return null;
                }
                knownRoomMarks|=bit;
                if(ReadControls){
                    progress.roomMarks=knownRoomMarks;
                    MarkProgressChanged();
                }
                if(CanMatchNumbers)yield return MatchRoomNumbers();
            }finally{
                Destroy(sketch.texture);
                sketch=null;
                Time.timeScale=speed;
                InSequence=nested;
                resumeFrame=Time.frameCount;
            }
        }

        // Shared wall bounds for floors 1, 3 and 4, in floor-local X/Z metres.
        static readonly Rect[] mapRooms={
            Rect.MinMaxRect(-4.7f,8.95f,4.7f,15.75f),
            Rect.MinMaxRect(-16,0,-8,5),Rect.MinMaxRect(-16,5,-8,10),Rect.MinMaxRect(-16,10,-8,17),
            Rect.MinMaxRect(-16,17,-8,24),Rect.MinMaxRect(-16,24,-8,30),
            Rect.MinMaxRect(8,0,16,7.5f),Rect.MinMaxRect(8,7.5f,16,15),
            Rect.MinMaxRect(8,18.5f,16,24.45f),Rect.MinMaxRect(8,24.45f,16,30),
            Rect.MinMaxRect(-4.7f,20.02f,4.7f,25.04f),Rect.MinMaxRect(-4.7f,25.04f,4.7f,30),
            Rect.MinMaxRect(-16,34.35f,-8.2f,42),Rect.MinMaxRect(-8.2f,34.35f,-1.52f,42),
            Rect.MinMaxRect(3.56f,34.35f,10,42),Rect.MinMaxRect(10,34.35f,16,42)
        };
        static readonly string[,] roomNames={
            {"원무과 · 접수실","남자 화장실","여자 화장실","제1진료실","응급실","관리실","약국","조제실",
             "제2진료실","주사실","처치실","간호사 대기실","비상발전기실","린넨 창고","전기실","창고"},
            {"검사 접수실","남자 화장실","여자 화장실","채혈실","영상검사실","의무기록실","검사실","검체 보관실",
             "내시경실","회복실","준비실","간호사 대기실","방송실","기록 창고","연구실","표본실"},
            {"격리 관제실","남자 화장실","여자 화장실","401호","402호","보호실","전실","오염물 보관실",
             "403호","404호","격리 치료실","간호사 대기실","비상 전력실","폐기물 창고","전기실","창고"}
        };

        static string LobbyName(int floor)=>floor==0?"외래 대기":"병동 로비";
        internal Rect ClinicBoundsAt(Vector2 point){
            int index=ClinicRoomIndex(point);
            if(index==clinics.rooms.Length)throw new System.InvalidOperationException($"No clinic room at {point}");
            var room=clinics.rooms[index];
            return Rect.MinMaxRect(room.left,room.bottom,room.right,room.top);
        }
        // The index after the last room denotes the connected corridor.
        int ClinicRoomIndex(Vector2 point){
            clinics??=JsonUtility.FromJson<ClinicPlan>(outpatientPlan.text);
            for(int i=0;i<clinics.rooms.Length;i++){
                var room=clinics.rooms[i];
                if(Rect.MinMaxRect(room.left,room.bottom,room.right,room.top).Contains(point))return i;
            }
            return clinics.rooms.Length;
        }
        string MapLocation(int floor,Vector3 local){
            var point=new Vector2(local.x,local.z);
            if(floor==1){
                int index=ClinicRoomIndex(point);
                if(index<clinics.rooms.Length)return "2F "+clinics.rooms[index].name;
                return local.z>=35.5f?"2F 계단":"2F 복도";
            }
            for(int i=0;i<mapRooms.Length;i++)
                if(mapRooms[i].Contains(point))return $"{floor+1}F {roomNames[floor==0?0:floor-1,i]}";
            string area=local.z switch{
                <0 when floor==0=>"정문 밖",
                <8.95f=>LobbyName(floor),
                <30=>"복도",
                <34.35f=>"직원 통로",
                _=>"계단"
            };
            return $"{floor+1}F {area}";
        }

        // Wall centers in the 1127 x 1396 map artwork. Positive Z points up the page.
        static Vector2 PlanPoint(float x,float z)=>new(Mathf.Lerp(138,989,(x+16)/32),Mathf.Lerp(1263,143,z/42));

        void DrawMapNotes(Vector2 start,float scale,Vector2 here){
            if(level>1)return;
            void Stamp(Texture2D mark,Vector2 center,float width,float height){
                var p=start+center*scale;
                GUI.DrawTexture(new Rect(p.x-width*scale*.5f,p.y-height*scale*.5f,width*scale,height*scale),mark);
            }
            for(int i=0;i<hallBlocks.Length;i++){
                var block=hallBlocks[i];
                if(block.floor!=level||(knownHallBlocks&(1<<i))==0)continue;
                var point=PlanPoint(block.x,block.z);
                var saved=GUI.matrix;
                if(block.across)GUIUtility.RotateAroundPivot(90,start+point*scale);
                Stamp(MapInk.Hatching,point,block.span*1120f/42,36);
                GUI.matrix=saved;
            }
            void DoorMark(HospitalDoor door,Texture2D mark){
                var location=door.transform.localPosition;
                var center=PlanPoint(location.x,location.z);
                // Leave the player arrow on its true position when standing against a door.
                var delta=center-here;
                if(delta.sqrMagnitude<36*36)center=here+delta.normalized*36;
                Stamp(mark,center,52,54);
            }
            if(level==1){
                // Point at the east wall landing, leaving the printed lift symbol visible.
                if(progress.secondFloorMapOpened||ShowingMapIntro&&mapIntroLine==secondFloorIntro.Length-1)
                    Stamp(MapInk.Destination,PlanPoint(16,16.75f)+new Vector2(0,-35),56,72);
                foreach(var entry in roomMarks){
                    bool drawing=sketch?.glyph==entry.glyph;
                    if(!drawing&&(knownRoomMarks&entry.bit)==0)continue;
                    // A two-line translated label needs a little more space below the crescent.
                    var displacement=entry.offset;
                    if(GameText.Language!=0&&entry.glyph==7)displacement.y=-45;
                    var center=entry.label+displacement;
                    bool numbered=(progress.numberedMarks&entry.bit)!=0;
                    // Keep the number and symbol together when avoiding the player arrow.
                    bool star=entry.glyph==1;
                    var offset=star?new Vector2(10,-32):new Vector2(entry.glyph==9?44:37,0);
                    if((center-here).sqrMagnitude<48*48||numbered&&(center+offset-here).sqrMagnitude<38*38)
                        center=entry.label-displacement;
                    // The short ultrasound room only has space beside its label.
                    float size=entry.offset.x==0?50:41;
                    Stamp(drawing?sketch.texture:MapInk.RoomMark(entry.glyph),center,size,size*1.04f);
                    if(numbered){
                        // The ultrasound label fills the middle row. Write just above the star.
                        var writing=matching?.number;
                        var digit=writing?.glyph==entry.glyph?writing.texture:MapInk.Number(entry.glyph);
                        Stamp(digit,center+offset,star?22:28,star?29:38);
                    }
                }
                clinics??=JsonUtility.FromJson<ClinicPlan>(outpatientPlan.text);
                foreach(var room in clinics.rooms){
                    if(!ClinicCleared(room.name))continue;
                    // Use the lower corners to leave the glyph and number above the name.
                    var check=PlanPoint(room.right-1.05f,room.bottom+1.05f);
                    if((check-here).sqrMagnitude<42*42)check=PlanPoint(room.left+1.05f,room.bottom+1.05f);
                    Stamp(MapInk.Check,check,34,31);
                }
                if(FlowerGame){
                    foreach(var door in doors)
                        if(door&&door.transform.parent==floors[1].transform)DoorMark(door,MapInk.Cross);
                    return;
                }
                foreach(var entry in clinicLocks){
                    if(entry.Value==DoorId.Theatre){
                        DoorMark(entry.Key,MapInk.Cross);
                    }else if((entry.Key==scopeOne||entry.Key==dressingNorth||entry.Key==treatmentDoor)&&entry.Key.Braced){
                        if(entry.Key!=scopeOne||!BlinkScopeCross)DoorMark(entry.Key,MapInk.Cross);
                    }else if(knownLocks.Contains(entry.Value)||chains.TryGetValue(entry.Key,out var chain)&&knownLocks.Contains(chain.id))DoorMark(entry.Key,MapInk.Padlock);
                }
                return;
            }
            for(int i=0;i<mapRooms.Length;i++){
                if(!RoomCleared(i))continue;
                var room=mapRooms[i].center;
                var check=PlanPoint(room.x,room.y)+new Vector2(57,-38);
                if((check-here).sqrMagnitude<42*42)check.x-=114;
                Stamp(MapInk.Check,check,34,31);
            }
            if(PharmacyBroken)DoorMark(pharmacy,MapInk.Cross);
            if(clinicCross)DoorMark(clinicEntrance,MapInk.Cross);
            if(knownLocks.Contains(DoorId.Emergency))DoorMark(emergencyLink,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.Reception))DoorMark(receptionExit,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.TreatmentWest))DoorMark(treatmentWest,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.TreatmentSouth))DoorMark(treatmentSouth,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.ExamWest))DoorMark(examWest,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.ExamNorth))DoorMark(examNorth,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.InjectionWest))DoorMark(injectionWest,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.Dispensary))DoorMark(dispensaryLink,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.Generator))DoorMark(generatorDoor,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.Electrical))DoorMark(electricalDoor,MapInk.Padlock);
            if(knownLocks.Contains(DoorId.Storage))DoorMark(storageDoor,MapInk.Padlock);
            // Map ownership is restored by both checkpoints and chapter skips.
            var upstairs=PlanPoint(1,42);
            if(HasMap)Stamp(MapInk.Destination,upstairs+new Vector2(0,-35),56,72);
            if(knownLocks.Contains(DoorId.Upstairs))Stamp(MapInk.Padlock,upstairs+new Vector2(49,-24),52,54);
            if(knownLocks.Contains(DoorId.StorageLink))DoorMark(storageLink,MapInk.Padlock);
        }

        // Derive the ink from saved puzzle outcomes. Empty rooms never auto-complete.
        bool ClinicCleared(string name)=>name switch{
            "신경과"=>neuroSave<0,
            "흉부외과"=>(crawlerLoot&CrawlerLoot.Escaped)!=0,
            "특수촬영실"=>filmProgress==FilmStage.Broken,
            "폐기능검사실"=>progress.lungCleared,
            "여자 화장실" or "남자 화장실" or "채혈실"=>progress.treatmentEntered,
            "처치실"=>treatmentDoor.Braced,
            "초음파실"=>collectedUltrasound==(1<<ultrasoundSpots.Length)-1&&(knownRoomMarks&(1<<1))!=0,
            "CT실"=>progress.dressingRouteShown||DressingRoutePending&&!CTGlass.InRoom(player.transform.position),
            "제1내시경실"=>exitedScopeOne&&(!scopeOne.Braced||!progress.dressingRouteShown&&!BlinkScopeCross),
            "제2내시경실"=>(defeatedUpper&ScopePatientBit)!=0,
            "내시경 회복실"=>watcherAwake,
            "내과"=>progress.mannequinPair<0,
            "소아청소년과"=>pediatricScare==PediatricStage.Won,
            _=>false
        };

        bool RoomCleared(int room)=>room switch{
            0=>Entered&&HasStaffBadge&&HasMap,
            1=>markedPane!=0&&BowlFilled&&chipState==ChipState.Identified,
            2=>pawnLocation==pawnInBag,
            3=>safeState>=SafeState.CarryingKey&&records.Contains(RecordId.Letter),
            4=>PatientGimmickCleared,
            5=>AllGuardKeys&&records.Contains(RecordId.DutyLog)&&records.Contains(RecordId.GuardPhoto),
            6=>PharmacyBroken&&records.Contains(RecordId.PharmacyNote)&&trialState>=TrialState.Open,
            7=>lab.Complete,
            8=>HasRustyExamKey||lab.Complete,
            9=>HasParkBadge&&records.Contains(RecordId.Appeal),
            10=>releasedDoors.Contains(DoorId.TreatmentWest)&&releasedDoors.Contains(DoorId.TreatmentSouth),
            11=>LoungeSeen,
            13=>collectedLinen==(1<<linenSpots.Length)-1,
            15=>releasedDoors.Contains(DoorId.StorageLink),
            _=>false
        };

        void DrawLocationLegend(Rect close,bool outside){
            float width=outside?208:level==1&&GameText.Language!=0?192:152;
            var row=new Rect(close.xMax-width,close.yMax+8,width,44);
            GUI.DrawTexture(row,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.018f,.024f,.03f,.88f),0,8);
            if(outside){
                SafeText(row,"현재 위치   정문 밖",20,Color.white);
                return;
            }
            GUI.DrawTexture(new Rect(row.x+12,row.y+6,26,32),MapInk.Arrow);
            SafeText(new Rect(row.x+38,row.y,width-46,row.height),level==1?GameText.Get("ui.location"):"현재 위치",20,Color.white);
        }

        static readonly string[] secondFloorIntro={
            "line.map.print","line.map.block","line.map.test","line.map.go"
        };
        int mapIntroLine=-1;
        bool ShowingMapIntro=>(mapOpen||inventoryMapOpen)&&mapIntroLine>=0;
        bool MapEventActive=>orthoMap||forcedClinicMap||ShowingMapIntro||dressingLine>=0||sketch!=null||matching!=null;
        Rect mapCloseButton;

        bool forcedClinicMap;
        IEnumerator ShowEscapeRoute(){
            TakePrintedMap();
            forcedClinicMap=true;
            OpenFloorMap();
            while(ShowingMapIntro)yield return null;
            yield return new WaitForSecondsRealtime(.85f);
            forcedClinicMap=mapOpen=false;
            Resume(false);
        }

        void OpenFloorMap(bool automatic=false){
            if(!CanViewMap)return;
            mapIntroLine=-1;
            if(!forcedClinicMap&&DressingRoutePending&&!CTGlass.InRoom(player.transform.position)){
                StartCoroutine(BeginDressingRoute(automatic));
            }else if(level==1&&!progress.secondFloorMapOpened){
                mapIntroLine=0;
            }else if(CanMatchNumbers){
                StartCoroutine(MatchRoomNumbers());
                return;
            }
            if(InventoryOpen)inventoryMapOpen=true;
            else{mapOpen=true;Resume(true);}
        }

        bool HandleMapInput(Keyboard k){
            bool click=Mouse.current?.leftButton.wasPressedThisFrame==true;
            bool advance=click||k!=null&&(Down(Key.E)||k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame);
            if(dressingLine>=0){
                if(advance&&DressingLineTime>=0)AdvanceDressingRoute();
                return false;
            }
            if(!MapEventActive)return BackPressed(k)||Down(Key.M)||click&&mapCloseButton.Contains(PadPointer());
            if(ShowingMapIntro&&advance){
                if(++mapIntroLine==secondFloorIntro.Length){
                    mapIntroLine=-1;
                    progress.secondFloorMapOpened=true;
                    MarkProgressChanged();
                    if(!forcedClinicMap&&CanMatchNumbers)StartCoroutine(MatchRoomNumbers());
                }
            }
            return false;
        }

        void DrawFloorMap(){
            if(!CanViewMap||Event.current.type!=EventType.Repaint)return;
            if(level!=1)mapText??=new GUIStyle(style){
                fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
                padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Overflow
            };
            GUI.color=new Color(.012f,.025f,.038f,.87f);
            bool drawingOnly=sketch!=null&&matching==null;
            GUI.DrawTexture(drawingOnly?new Rect(0,0,Screen.width,Screen.height):uiBounds,Texture2D.whiteTexture);
            GUI.color=Color.white;
            bool speaking=orthoMap||matching!=null||ShowingMapIntro||dressingLine>0||dressingLine==0&&DressingLineTime>=0;
            // The moving phone passes behind the text while sliding into place.
            if(matching!=null&&matching.lift>0)DrawMapPhone(matching.lift);
            if(speaking)opening.DrawMapShade(uiBounds);
            mapCloseButton=MapEventActive?default:DrawSafeExit(Binding(Key.M),"닫기");
            var previous=GUI.matrix;
            // On narrow displays keep the plan clear of the controls and legend.
            float unit=Screen.width/uiBounds.width;
            float right=MapEventActive?Screen.width:(mapCloseButton.xMin-uiBounds.xMin-12)*unit;
            // Leave the entire plan above the speaker's name and between the puzzle controls.
            float height=speaking?Screen.height-244*unit:Screen.height;
            float scale=Mathf.Min(right/1127f,height/1396f)*.96f;
            if(speaking)scale=Mathf.Min(scale,400*unit/1127f);
            var start=new Vector2(Mathf.Min((Screen.width-1127*scale)*.5f,right-1127*scale),(height-1396*scale)*.5f);
            GUI.matrix=Matrix4x4.identity;
            GUI.DrawTexture(new Rect(start.x,start.y,1127*scale,1396*scale),CurrentPlan);
            Color ink=new Color32(16,48,51,255),teal=new Color32(29,91,84,255),rust=new Color32(145,49,24,255);
            void Print(string text,Vector2 point,int size,Color color,float maxWidth=204){
                mapText.fontSize=Mathf.RoundToInt(size*scale);
                if(GameText.Language!=0){
                    text=GameText.T(text);
                    float limit=maxWidth*scale;
                    float w=mapText.CalcSize(new GUIContent(text)).x;
                    if(w>limit)mapText.fontSize=Mathf.Max(1,Mathf.FloorToInt(mapText.fontSize*limit/w));
                }
                GUI.contentColor=color;
                Vector2 p=start+point*scale;
                GUI.Label(new Rect(p.x-220*scale,p.y-32*scale,440*scale,64*scale),text,mapText);
            }
            Vector3 world=floors[level].transform.InverseTransformPoint(player.transform.position);
            bool outside=FlowerGame||level==0&&world.z<0;
            Vector2 here=world.z>=42?PlanPoint(1,41.4f):PlanPoint(world.x,world.z);
            // The second-floor artwork already includes its own labels and lift.
            if(level!=1){
                // The stair destination pin sits in the title row at x=590.
                if(GameText.Language!=0)
                    Print(GameText.T("명숙 종합병원")+" / "+(level+1)+"F",new Vector2(310,88),40,ink,468);
                else Print(level==0?firstFloorMapName:$"명숙 종합병원    /    {level+1}층 안내도",new Vector2(386,88),40,ink);
                Print("32 × 42 m",new Vector2(906,91),27,teal);
                // Both landings face west at the end of the east hall. The door line
                // is 83 px across and 42 px down in the 88 x 84 map symbol.
                if(level==0){
                    if(!mapElevator)mapElevator=Resources.Load<Texture2D>("MapElevator");
                    var door=start+PlanPoint(16,16.75f)*scale;
                    GUI.DrawTexture(new Rect(door.x-83*scale,door.y-42*scale,88*scale,84*scale),mapElevator);
                }
                void Place(string text,Vector2 point,Color color,float maxWidth=204){
                    if(!outside&&Mathf.Abs(here.x-point.x)<100&&Mathf.Abs(here.y-point.y)<36)
                        point.y+=here.y>=point.y?-36:36;
                    Print(text,point,27,color,maxWidth);
                }
                for(int i=0;i<mapRooms.Length;i++){
                    var room=mapRooms[i].center;
                    float width=PlanPoint(mapRooms[i].xMax,0).x-PlanPoint(mapRooms[i].xMin,0).x;
                    Place(roomNames[level==0?0:level-1,i],PlanPoint(room.x,room.y),ink,width-18);
                }
                Place("직원 통로",PlanPoint(0,32.2f),teal);
                Place(LobbyName(level),PlanPoint(0,4.6f),teal);
                Place(level==0?"↑ 2층":level==2?"↓ 2층  ↑ 4층":"↓ 3층",PlanPoint(1,40),teal,116);
                if(level==0)Print("정문",new Vector2(564,1301),29,rust);
            }
            if(orthoCaption||dressingLine>=0)DrawDressingRoute(start,scale);
            DrawMapNotes(start,scale,here);
            if(!outside){
                var look=floors[level].transform.InverseTransformDirection(player.view.transform.forward);
                var pivot=start+here*scale;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,pivot);
                GUI.DrawTexture(new Rect(pivot.x-80*scale,pivot.y-120*scale,160*scale,120*scale),MapInk.ViewCone);
                GUI.DrawTexture(new Rect(pivot.x-26*scale,pivot.y-32*scale,52*scale,64*scale),MapInk.Arrow);
            }
            GUI.matrix=previous;
            GUI.contentColor=Color.white;
            if(matching!=null)DrawNumberMatch();
            else if(sketch==null){
                if(!MapEventActive)DrawLocationLegend(mapCloseButton,outside);
                if(orthoCaption){
                    opening.DrawMapCaption(this,"으음... 여기서 나가면 곧바로 엘리베이터야.",ArrivalDialogue.Serious,false);
                }else if(dressingLine>=0&&DressingLineTime>=0){
                    var line=dressingLines[dressingLine];
                    opening.DrawMapCaption(this,line.text,line.face,true);
                }else if(ShowingMapIntro)opening.DrawMapCaption(this,GameText.Get(secondFloorIntro[mapIntroLine]),mapIntroLine==0?ArrivalDialogue.Smile:ArrivalDialogue.Serious,true);
            }
        }
    }
}
