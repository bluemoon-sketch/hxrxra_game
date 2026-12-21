using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly Vector3 drawersAtDoor=new(-2.94f,0,24.89f);
        static readonly Vector3 scopesAtDoor=new(-1.865f,0,24.88f);
        Transform scopeDrawers,scopeCabinet;
        BarricadePose barricade;
        bool crossingIntoScope;

        void PrepareBarricade(){
            if(scopeDrawers)return;
            var prep=endoscopy.transform.Find("Scope Room I - Prep");
            scopeDrawers=prep.Find("SupplyStation");
            scopeCabinet=endoscopy.transform.Find("Scope Room I - Video endoscopy/ScopeCabinet");
            // These are separate props in the furnished room. Preserve their world poses.
            foreach(string item in new[]{"ScopeKit","SharpsBin","AmberJar"})
                prep.Find(item).SetParent(scopeDrawers,true);
        }

        void SealScopeRoom(){
            PrepareBarricade();
            scopeOne.Swing(0,-1);
            scopeOne.Braced=true;
            knownLocks.Add(DoorId.ScopeOne);
            scopeDrawers.SetPositionAndRotation(drawersAtDoor,Quaternion.Euler(0,90,0));
            scopeCabinet.SetPositionAndRotation(scopesAtDoor,Quaternion.identity);
            Physics.SyncTransforms();
        }

        void CheckBarricade(){
            if(!scopeOne||!scopeOne.Open||scopeOne.Side>=0||scopeOne.OpeningByMonster){
                crossingIntoScope=false;
                return;
            }
            var p=player.transform.position-scopeOne.transform.position;
            if(p.z<0)crossingIntoScope=Abs(p.x)<scopeOne.span*.5f+.45f&&p.z>-2f;
            if(p.z>1.9f||Abs(p.x)>1.5f)crossingIntoScope=false;
            if(!crossingIntoScope||p.z<.24f||Abs(p.x)>scopeOne.span*.5f||player.hp<=0||
                player.Busy||BlockInput||Hidden)return;
            crossingIntoScope=false;
            StartCoroutine(BarricadeScopeRoom());
        }

        sealed class BarricadePose {
            readonly HororaPlayer hero;
            readonly Transform root,hips,spine,head;
            readonly HororaTumble.Limb leftLeg,rightLeg;
            readonly Quaternion[] leftRest;
            static Quaternion[] FingerPose(Transform[] joints)=>System.Array.ConvertAll(joints,j=>j.localRotation);
            public Transform unit;
            public HospitalDoor door;
            public bool tall;
            public float weight,drive,look,nod;
            public int leaf;

            public BarricadePose(HororaPlayer actor){
                hero=actor;
                leftRest=FingerPose(hero.leftFingers);
                root=hero.transform;
                var bones=actor.visual.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
                hips=Bone("Hips");
                spine=Bone("Spine");
                head=Bone("Head");
                leftLeg=new(Bone("Thigh.L"),Bone("Shin.L"),Bone("Foot.L"));
                rightLeg=new(Bone("Thigh.R"),Bone("Shin.R"),Bone("Foot.R"));
            }

            public void Apply(){
                hero.PoseFreeArm();
                // The equipped crowbar can leave the right fingers curled on entry.
                foreach(var joint in hero.gripJoints)joint.localRotation=Quaternion.identity;
                for(int i=0;i<leftRest.Length;i++)hero.leftFingers[i].localRotation=leftRest[i];
                if(!door&&!unit){
                    spine.rotation=Quaternion.AngleAxis(look*.32f,root.up)*spine.rotation;
                    head.rotation=Quaternion.AngleAxis(look*.68f,root.up)*Quaternion.AngleAxis(nod,root.right)*head.rotation;
                    return;
                }
                if(weight<=0)return;
                var a=leftLeg.FootPosition(root);
                var b=rightLeg.FootPosition(root);
                float bend=door?14*drive:(tall?-4:17)+drive*(tall?21:14);
                float downward=door?.04f*drive:(tall?.063f:.17f);
                hips.position+=root.TransformDirection(0,-downward,door?.08f*drive:-.025f+.064f*drive)*weight;
                spine.rotation=Quaternion.AngleAxis(bend*weight,root.right)*spine.rotation;
                head.rotation=Quaternion.AngleAxis((door?-5:tall?4-14*drive:8-19*drive)*weight,root.right)*head.rotation;
                if(door){
                    float reach=(leaf==0?1:-1)*weight;
                    spine.rotation=Quaternion.AngleAxis(reach*(27-49*drive),root.up)*spine.rotation;
                    head.rotation=Quaternion.AngleAxis(11*reach,root.up)*head.rotation;
                }
                leftLeg.Reach(root,a,new(-.31f,0,1),weight,true);
                rightLeg.Reach(root,b,new(.31f,0,1),weight,true);
                Palm(-1,hero.leftShoulder,hero.leftElbow,hero.leftPalm,hero.leftIndex,hero.leftLittle);
                Palm(1,hero.rightPalm.parent.parent,hero.rightPalm.parent,hero.rightPalm,hero.knuckle,hero.pinky);
            }

            void Palm(int side,Transform arm,Transform elbow,Transform wrist,Transform index,Transform little){
                if(door&&side!=(leaf==0?1:-1))return;
                var axis=(index.position+little.position)*.5f-wrist.position;
                var normal=Vector3.Cross(axis,index.position-little.position)*side;
                var fingers=Vector3.up;
                var facing=root.forward;
                Vector3 contact;
                if(door){
                    var hinge=door.hinges[leaf];
                    contact=hinge.TransformPoint(side*(door.span*.5f-.009f),1.19f,.035f);
                    facing=-hinge.forward;
                }else{
                    float grip=tall?1.307f:.89f;
                    contact=unit.position+root.right*(side*(tall?.208f:.223f))+Vector3.up*grip-root.forward*(tall?.218f:.25f);
                    fingers=Vector3.Slerp(root.forward,Vector3.up,drive);
                    facing=Vector3.Slerp(Vector3.down,root.forward,drive);
                    if(!tall)contact+=root.forward*(.058f*(1-drive));
                    contact.y-=(tall?.022f:.097f)*drive;
                }
                var rotation=Quaternion.LookRotation(facing,fingers)*Quaternion.Inverse(Quaternion.LookRotation(normal,axis))*wrist.rotation;
                var goal=contact-facing*.024f-fingers*axis.magnitude;
                SolveArm(arm,elbow,wrist,Vector3.Lerp(wrist.position,goal,weight),
                    Quaternion.Slerp(wrist.rotation,rotation,weight),root.TransformDirection(side*.62f,-1,-.32f));
                if(side<0)hero.AlignLeftWrist(true);
                else hero.tour.AlignRightWrist(0,weight);

                // Hook the fingertips over the rail on the pull and flatten
                // the palms as her weight shifts forward. Never compound the curl.
                var joints=side<0?hero.leftFingers:hero.gripJoints;
                float gripAngle=door?0:weight*(1-drive)*(tall?1:.16f);
                for(int i=0;i<8;i++){
                    var joint=joints[i];
                    float curl=gripAngle*(i%2==0?31:48);
                    joint.rotation=Quaternion.AngleAxis(curl,root.right)*joint.rotation;
                }
            }
        }

        IEnumerator BarricadeScopeRoom(){
            PrepareBarricade();
            InSequence=true;
            if(selectionOutline)ReleaseSelectionOutline();
            var body=player.transform;
            var beam=player.flashlight;
            float lens=player.view.fieldOfView,power=beam.intensity,angle=beam.spotAngle;
            bool torch=player.TorchEquipped,lit=player.lightOn;
            try{
                player.PrepareForBite();
                player.SetRoomTorch(false);
                beam.enabled=true;
                beam.intensity=5.2f;
                beam.spotAngle=96;
                barricade=new BarricadePose(player);
                var start=body.position;
                var turn=body.rotation;
                var sill=new Vector3(-2.5f,start.y,25.55f);
                player.UpdateGait(1.6f,false);
                yield return Shot(.62f,u=>{
                    var entry=Vector3.Lerp(start,sill,Soft(u*1.25f));
                    entry.x-=.39f*Soft((u-.36f)/.64f);
                    body.SetPositionAndRotation(entry,Quaternion.Slerp(turn,Quaternion.Euler(0,180,0),Soft((u-.15f)/.76f)));
                    FilmShot(new(-3.45f+.37f*u,1.64f,27.78f),new(-2.5f,1.18f,25.1f),46);
                });
                // Each arm catches one leaf. Retreat from its arc and let momentum
                // carry it the rest of the way to the jamb.
                barricade.door=scopeOne;
                for(int i=0;i<2;i++){
                    barricade.leaf=i;
                    player.Animate("Idle",.10f);
                    int side=i==0?1:-1;
                    if(i==1)doorAudio.Interior(cues,scopeOne,true);
                    yield return Shot(.68f,u=>{
                        float swing=Clamp01((u-.30f)/.61f);
                        scopeOne.SwingLeaf(i,1-swing,-1);
                        barricade.weight=Soft(u/.28f)*(1-Soft((swing-.42f)/.44f));
                        barricade.drive=Sin(PI*Soft(swing));
                        body.position=sill+new Vector3(-side*(.39f-.16f*Soft(swing)),0,.19f*Soft(swing));
                        FilmShot(new(-3.08f+.58f*(i+u),1.64f,27.78f),new(-2.5f,1.18f,25.1f),46,
                            .56f*Max(0,1-Abs(u-.9f)*7));
                    });
                    if(i==0){
                        FilmSound("Foley/WallHitB",.26f);
                        var from=body.position;
                        player.UpdateGait(1.48f,false);
                        yield return Shot(.37f,u=>{
                            body.position=Vector3.Lerp(from,sill+Vector3.right*.39f,Soft(u));
                            FilmShot(new(-2.5f,1.64f,27.78f),new(-2.5f,1.18f,25.1f),46);
                        });
                    }
                }
                scopeOne.Swing(0,-1);
                barricade.door=null;
                yield return SpotScopeFurniture();
                yield return BarricadeCuts(scopeDrawers,drawersAtDoor,false);
                yield return BarricadeCuts(scopeCabinet,scopesAtDoor,true);
                SealScopeRoom();
                var finish=body.position;
                player.UpdateGait(1.32f,false,true);
                yield return Shot(.62f,u=>{
                    body.position=Vector3.Lerp(finish,new(-1.53f,start.y,26.24f),Soft(u));
                    Reveal(u);
                });
                player.Animate("Idle",.12f);
                yield return Shot(.42f,u=>Reveal(1+u*.68f));
                void Reveal(float u)=>FilmShot(new(-3.30f-.08f*u,1.78f,28.02f+.12f*u),new(-2.5f,1.05f,25.11f),48);
                yield return KnockOnScopeDoor();
                yield return AfterBarricade();
            }finally{
                barricade=null;
                if(player){
                    player.view.fieldOfView=lens;
                    player.SetRoomTorch(torch);
                    beam.enabled=player.lightOn=lit;
                    beam.intensity=power;
                    beam.spotAngle=angle;
                    player.ShowEquipment(true);
                    player.Animate("Idle",.10f);
                    player.PlaceCamera(1);
                }
                InSequence=false;
                resumeFrame=Time.frameCount;
            }
        }

        IEnumerator SpotScopeFurniture(){
            var body=player.transform;
            var pose=barricade;
            var start=body.position;
            player.UpdateGait(1.04f,false);
            yield return Shot(.52f,u=>{
                body.SetPositionAndRotation(start+new Vector3(-.21f,0,.46f)*Soft(u),Quaternion.Euler(0,180-79*Soft(u),0));
                pose.look=-29*Sin(PI*u);
                FilmShot(new(-3.74f,1.55f,27.62f),body.position+Vector3.up*1.14f,44);
            });
            player.Animate("Idle",.10f);
            // Her eyes lead the shoulders across the room, then settle on the cabinet.
            void Frame(float t){
                float glance=Soft(t/.39f);
                float find=Soft((t-.56f)/.51f);
                float settle=Soft((t-1.08f)/.22f);
                float pop=Sin(PI*Soft((t-1.14f)/.33f));
                pose.look=29*glance-74*find+13*settle;
                pose.nod=5*glance-3*find+6*settle-12*pop;
                body.rotation=Quaternion.Euler(0,101+12*Soft((t-.13f)/.32f)-36*Soft((t-.7f)/.56f),0);
                FilmShot(new(-.97f-.13f*find,1.49f,25.37f),body.position+Vector3.up*1.46f,39-2*find);
            }
            yield return Shot(1.14f,u=>Frame(u*1.14f));
            var overlay=new GameObject("Horora idea",typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(transform,false);
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=opening.canvas.sortingOrder;
            try{
                var bulb=new GameObject("Idea",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
                bulb.transform.SetParent(overlay.transform,false);
                bulb.raycastTarget=false;
                bulb.texture=Resources.Load<Texture2D>("HororaIdea");
                var rect=bulb.rectTransform;
                var view=player.view;
                FilmSound("Foley/ScopeIdea",.46f);
                yield return Shot(.84f,u=>{
                    Frame(1.14f+.84f*u);
                    float appear=Soft(u/.18f);
                    float size=1.16f*appear-.16f*Soft((u-.18f)/.15f);
                    var point=head.position+view.transform.up*(.36f+.045f*appear)+view.transform.right*.10f;
                    rect.anchorMin=rect.anchorMax=view.WorldToViewportPoint(point);
                    rect.anchoredPosition=Vector2.zero;
                    rect.sizeDelta=Vector2.one*(view.pixelHeight*.167f*size);
                    rect.localRotation=Quaternion.Euler(0,0,17-26*appear+5*Soft((u-.18f)/.20f));
                    bulb.color=new Color(1,1,1,1-Soft((u-.82f)/.18f));
                });
            }finally{
                pose.look=pose.nod=0;
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
            }
        }

        IEnumerator KnockOnScopeDoor(){
            var doctor=internist.transform;
            var previous=new Pose(doctor.position,doctor.rotation);
            var hand=doctor.Find("Hip/Chest/ArmR/ArmRMid/ArmRTip");
            var elbow=hand.parent;
            var shoulder=elbow.parent;
            var left=scopeOne.hinges[0];
            var right=scopeOne.hinges[1];
            var leftRest=left.localPosition;
            var rightRest=right.localPosition;
            var stand=new Vector3(-2.71f,previous.position.y,23.71f);
            // Keep the reader's exclusion zone intact for normal navigation.
            internist.StageAtDoor(stand);
            doctor.rotation=Quaternion.identity;
            var torso=shoulder.parent;
            var rest=torso.localRotation;
            var upper=shoulder.localRotation;
            var fore=elbow.localRotation;
            var wrist=hand.localRotation;
            void Swing(float strike){
                torso.localRotation=rest;
                torso.rotation=Quaternion.AngleAxis(10*strike-2,Vector3.right)*torso.rotation;
                shoulder.localRotation=upper;
                elbow.localRotation=fore;
                hand.localRotation=wrist;
                var target=new Vector3(-2.23f,1.73f-.31f*strike,23.96f+.33f*strike);
                SolveArm(shoulder,elbow,hand,target,hand.rotation,new Vector3(.90f,-1,-.34f));
            }
            void Outside(float u){
                FilmShot(new(-1.06f,1.69f,23.36f+.42f*u),new(-2.52f,1.63f,24.02f),51);
            }
            // Damped displacement from each recorded impact, in seconds since contact.
            float Pulse(float t)=>t<=0?0:Sin(49*t)*Exp(-12*t);
            float Hit(float t)=>Soft((t+.15f)/.15f)*(1-Soft((t-.048f)/.25f));
            try{
                yield return Shot(.46f,u=>{
                    Swing(.42f*(1-Soft(u/.80f))+Hit((u-1)*.46f-.10f));
                    Outside(u);
                });
                FilmSound("Foley/ScopeDoctorPounds",.53f);
                yield return Shot(1.86f,u=>{
                    float t=u*1.86f;
                    float a=t-.10f,b=t-.53f,c=t-1.01f;
                    Swing(Hit(a)+Hit(b)+Hit(c));
                    float kick=Pulse(a)+.88f*Pulse(b)+1.36f*Pulse(c);
                    float rock=Pulse(a-.024f)+.88f*Pulse(b-.024f)+1.36f*Pulse(c-.024f);
                    left.localPosition=leftRest+Vector3.forward*(.016f*kick);
                    right.localPosition=rightRest+Vector3.forward*(.023f*kick);
                    // Rock about the feet so the tray and jars ride the counter.
                    scopeDrawers.SetPositionAndRotation(drawersAtDoor+new Vector3(-.007f*rock,0,.015f*rock),
                        Quaternion.Euler(.85f*rock,0,0)*Quaternion.Euler(0,90,0));
                    scopeCabinet.SetPositionAndRotation(scopesAtDoor+new Vector3(.007f*kick,0,.011f*kick),
                        Quaternion.Euler(1.06f*rock,-.45f*kick,0));
                    barricade.nod=-6*Abs(rock);
                    if(t<.12f)Outside(1);
                    else FilmShot(new(-3.26f,1.59f,27.64f),new(-2.12f,1.21f,24.94f),43,.37f*kick);
                });
            }finally{
                barricade.nod=0;
                left.localPosition=leftRest;
                right.localPosition=rightRest;
                internist.StageAtDoor(previous.position);
                doctor.rotation=previous.rotation;
                SealScopeRoom();
            }
        }

        IEnumerator AfterBarricade(){
            var body=player.transform;
            opening.Begin(player,ArrivalDialogue.Scene.ScopeBarricade);
            float wonder=0;
            while(opening.BlocksInput){
                if(opening.Line>0)wonder=Min(1,wonder+Time.deltaTime/.68f);
                barricade.look=31*Soft(wonder);
                barricade.nod=6*Sin(wonder*PI);
                body.rotation=Quaternion.Euler(0,180+27*Soft(wonder),0);
                FilmShot(new(-3.27f,1.52f,25.26f),body.position+new Vector3(-.29f,1.16f,0),36);
                yield return null;
            }
            player.yaw=body.eulerAngles.y;
            player.pitch=8;
        }

        static float Soft(float t)=>SmoothStep(0,1,t);

        // Skip the haul. Match the hand placement across the cut and let the
        // scrape run continuously from first contact to the hit on the door.
        IEnumerator BarricadeCuts(Transform unit,Vector3 end,bool tall){
            var body=player.transform;
            var pose=barricade;
            pose.unit=unit;
            pose.tall=tall;
            pose.drive=0;
            var grip=unit.position+Vector3.up*(tall?1.31f:.89f)-Vector3.right*.23f;
            float floor=body.position.y;
            float stand=tall?.648f:.69f;
            body.SetPositionAndRotation(unit.position+new Vector3(-stand,floor,0),Quaternion.Euler(0,90,0));
            float reach=tall?.32f:.36f;
            yield return Shot(reach,u=>{
                pose.weight=Soft(u);
                var eye=grip+(tall?new Vector3(-.69f,.13f,-1.02f):new Vector3(-.68f,.36f,-1.12f));
                FilmShot(eye+Vector3.right*(.06f*u),grip-Vector3.right*.14f,tall?32:36);
            });
            FilmSound(tall?"Foley/ScopeCabinetBrace":"Foley/ScopeDrawerBrace",tall?.52f:.55f);
            float impact=tall?.70f:.56f;
            float cut=tall?.29f:.21f;
            float tail=tall?.35f:.26f;
            var facing=Quaternion.Euler(0,180,0);
            var rotation=tall?Quaternion.identity:Quaternion.Euler(0,90,0);
            yield return Shot(impact+tail,u=>{
                float t=u*(impact+tail);
                if(t<cut)return;
                // Show only the final few centimetres. The shoes stay put while
                // the shoulders follow through and the elbows absorb the stop.
                float push=InverseLerp(cut,impact,t);
                float settle=InverseLerp(impact,impact+tail,t);
                float recoil=Sin(PI*settle)*(1-settle);
                float gap=(tall?.17f:.14f)*(1-push*push)+.014f*recoil;
                unit.SetPositionAndRotation(end+Vector3.forward*gap,rotation);
                body.SetPositionAndRotation(end+new Vector3(0,floor,stand+.04f),facing);
                pose.drive=.74f+.26f*push-.11f*recoil;
                pose.weight=1-Soft((settle-.30f)/.70f);
                var eye=tall?new Vector3(-3.53f,1.52f,26.15f):new Vector3(-1.36f,1.32f,25.74f);
                var aim=end+new Vector3(0,tall?1.27f:.85f,.24f+.11f*(1-push));
                FilmShot(eye,aim,tall?38:37,.67f*(1-settle)*Sin(PI*Clamp01(settle*2.4f)));
            });
            pose.unit=null;
        }
    }
}
