using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        bool windowPose;
        float ramLoad,thrust,recoil,gaze;
        internal void Backpedal(){
            Play("Walk",.08f,true);
            clips["Walk"].normalizedTime=1;
            clips["Walk"].speed=-1.26f;
        }
        internal void WindUp(float load,float drive,float rebound,float look){
            windowPose=true;
            ramLoad=load;
            thrust=drive;
            recoil=rebound;
            gaze=look;
        }
        // Add to the animated gait after sampling, keeping the claws low as the back arches.
        void PoseWindowStrike(){
            chestJoint.localRotation*=Quaternion.Euler(17*ramLoad-24*thrust-17*recoil-12*gaze,9*ramLoad-5*thrust,6*ramLoad-9*recoil);
            headJoint.localRotation*=Quaternion.Euler(-32*ramLoad-13*thrust+26*recoil-19*gaze,-10*ramLoad,11*recoil-7*gaze);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                shoulders[i].localRotation*=Quaternion.Euler(-13*ramLoad-10*thrust+17*recoil,
                    sign*(14*ramLoad+7*thrust),sign*(15*ramLoad+9*recoil));
                elbows[i].localRotation*=Quaternion.Euler(35*ramLoad+22*thrust,0,sign*(20*ramLoad-13*thrust+12*recoil));
                wrists[i].localRotation*=Quaternion.Euler(-23*ramLoad+18*thrust,0,0);
            }
        }
    }

    public sealed partial class HospitalTour {
        const string parkBadgeKey=checkpoint+".park117";
        public bool HasParkBadge {get;private set;}
        Texture2D parkArt,appealArt;
        Material parkPrint,appealPrint;
        Transform medicineChest,parkCard,appealSheet,elm;
        GameObject appealGlow;
        bool nearAppeal,appealOpen;
        readonly Transform[] trays=new Transform[4];
        GameObject parkGlow;
        float parkReach,parkLift;
        Vector3 parkRest;
        static readonly Vector3 windowStand=new(15.31f,.013f,26.88f);
        static readonly Vector3 cartStart=new(14.57f,0,25.61f),cartEnd=new(14.34f,0,24.98f);
        static readonly float[] extensions={.17f,.105f,.24f,.38f};
        static readonly int fracture=Shader.PropertyToID("_InjectionFracture");

        void PrepareInjectionRoom(){
            var gardens=GameObject.Find("Window gardens");
            // The original exterior terrain ends at the portico. Continue it beneath the east grove.
            var bank=grounds.transform.Find("Banks");
            var mud=bank?bank.Find("Banks_Mud"):null;
            if(mud&&gardens){
                var soil=Instantiate(mud,gardens.transform,false);
                soil.gameObject.layer=13;
                soil.SetPositionAndRotation(new Vector3(15.98f,.009f,27.5f),Quaternion.Euler(0,-90,0)*mud.rotation);
                soil.localScale=Vector3.Scale(soil.localScale,new Vector3(.52f,.52f,.18f));
            }
            if(gardens)foreach(Transform plant in gardens.transform){
                if(Mathf.Abs(plant.position.z-26.56f)>.05f||plant.position.x<0)continue;
                if(plant.name=="Elm")elm=plant;
                if(plant.name=="Bracken")plant.position+=Vector3.back*1.52f;
            }
            medicineChest=floors[0].transform.Find("Clinical furnishings/SupplyTrolley");
            var original=medicineChest.GetComponentInChildren<MeshRenderer>();
            var model=Instantiate(Resources.Load<GameObject>("WardClutter/Models/SlidingTrolley"),medicineChest,false);
            foreach(var part in model.GetComponentsInChildren<MeshRenderer>()){
                part.sharedMaterial=original.sharedMaterial;
                part.gameObject.layer=original.gameObject.layer;
                if(part.name.StartsWith("Drawer"))trays[part.name[6]-'0']=part.transform;
            }
            original.gameObject.SetActive(false);
            parkArt=Resources.Load<Texture2D>("StaffBadge/Park");
            parkPrint=new Material(badgePrint);
            parkPrint.SetTexture("_BaseMap",parkArt);
            parkCard=new GameObject("Park ID 117").transform;
            parkCard.SetParent(medicineChest,false);
            var card=Instantiate(badgeModel.gameObject,parkCard,false);
            card.GetComponent<MeshRenderer>().sharedMaterial=parkPrint;
            card.layer=11;
            parkGlow=PickupSparkle(parkCard,parkCard.position,false);
            appealArt=Resources.Load<Texture2D>("StaffBadge/Appeal");
            appealPrint=new Material(badgePrint);
            appealPrint.SetTexture("_BaseMap",appealArt);
            // The front of the laminated card uses the left half of its atlas.
            appealPrint.SetTextureScale("_BaseMap",new Vector2(2,1));
            appealPrint.SetFloat("_Smoothness",.07f);
            appealSheet=new GameObject("Seo's printed email").transform;
            appealSheet.SetParent(medicineChest,false);
            appealSheet.localRotation=Quaternion.Euler(90,185,0);
            var paper=Instantiate(badgeModel.gameObject,appealSheet,false);
            paper.layer=11;
            // Apply A4 dimensions outside the FBX axis conversion.
            appealSheet.localScale=new Vector3(2.5f,2.357f,.17f);
            paper.GetComponent<MeshRenderer>().sharedMaterial=appealPrint;
            appealGlow=PickupSparkle(medicineChest,appealSheet.position,false);
        }

        void ReleaseInjectionRoom(){
            Shader.SetGlobalFloat(fracture,0);
            if(parkPrint)Destroy(parkPrint);
            if(appealPrint)Destroy(appealPrint);
        }
        static float Phase(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void SlideChest(float t){
            float roll=Mathf.Clamp01((t-.34f)/.58f);
            float bounce=Mathf.Max(0,t-.92f);
            float kick=Mathf.Sin(bounce*27)*Mathf.Exp(-bounce*10);
            var pos=Vector3.Lerp(cartStart,cartEnd,roll*(1.28f-.28f*roll))+Vector3.forward*(.046f*kick);
            medicineChest.SetPositionAndRotation(pos,Quaternion.Euler(0,-7+13*roll-3*kick,0));
            for(int i=0;i<trays.Length;i++){
                float dt=Mathf.Max(0,bounce-(3-i)*.056f);
                float open=Phase(dt,0,.34f)+.065f*Mathf.Sin(dt*23)*Mathf.Exp(-dt*5);
                trays[i].position=medicineChest.TransformPoint(0,0,extensions[i]*open);
            }
            appealSheet.localPosition=new Vector3(-.009f,.678f,.045f+trays[3].localPosition.z);
            appealGlow.transform.position=appealSheet.position+Vector3.up*mapSparkle.transform.localPosition.y;
            parkCard.localPosition=new Vector3(.025f,.682f,.111f+trays[3].localPosition.z);
            parkCard.localRotation=Quaternion.Euler(90,174,0);
        }
        void RestoreInjectionRoom(bool done){
            HasParkBadge=done;
            SlideChest(done?6:0);
            parkCard.gameObject.SetActive(!done);
            parkGlow.SetActive(false);
            nearAppeal=appealOpen=false;
            bool pending=!records.Contains(RecordId.Appeal);
            appealSheet.gameObject.SetActive(pending);
            appealGlow.SetActive(done&&pending);
            Shader.SetGlobalFloat(fracture,done?1:0);
        }
        bool TryAppeal(bool use){
            if(!HasParkBadge||level!=0||!appealSheet.gameObject.activeInHierarchy||BlockInput||player.Busy)return false;
            var delta=appealSheet.position-player.transform.position;
            delta.y=0;
            if(delta.sqrMagnitude>1.4f*1.4f||Vector3.Dot(player.view.transform.forward,delta.normalized)<.15f)return false;
            nearAppeal=!use;
            if(use){
                player.StopLocomotion();
                appealOpen=true;
                Resume(true);
            }
            return true;
        }
        void CloseAppeal(){
            appealOpen=false;
            resumeFrame=Time.frameCount;
            if(InventoryOpen)return;
            RegisterRecord(RecordId.Appeal);
            appealSheet.gameObject.SetActive(false);
            appealGlow.SetActive(false);
            Resume(false);
        }
        bool CheckInjectionRoom(Vector3 pos){
            if(HasParkBadge||!Entered||level!=0||BlockInput||player.Busy||Hidden)return false;
            // First clear the south door. Catch a sideways entry as well as a sprint.
            if(pos.x<8.35f||pos.x>15.82f||pos.z<25.21f||pos.z>29.78f)return false;
            StartCoroutine(InjectionEncounter());
            return true;
        }

        void PoseParkPickup(){
            var body=player.transform;
            float bend=parkReach*(1-parkLift);
            chest.rotation=Quaternion.AngleAxis(36*bend,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(parkReach*18,body.right)*head.rotation;
            var target=Vector3.Lerp(parkRest,body.TransformPoint(.085f,1.21f,.343f),parkLift);
            var angle=body.rotation*Quaternion.Euler(90-61*parkLift,-6,0);
            var palm=Quaternion.LookRotation(angle*Vector3.up,angle*Vector3.left);
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var wrist=palm*new Vector3(.047f,0,-.166f)+Vector3.up*.012f;
            float arc=Mathf.Sin(Mathf.PI*parkReach);
            PoseRightArm(Vector3.Lerp(hand.position,target+wrist,parkReach)+Vector3.up*(.22f*arc),
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,parkReach),
                body.TransformDirection(.65f,-1,-.32f));
            AlignRightWrist(arc,parkReach);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                finger.localRotation=Quaternion.Slerp(finger.localRotation,player.closedGrip[i],parkReach*(i>=8?.62f:.24f));
            }
            if(parkLift>0)parkCard.SetPositionAndRotation(Vector3.Lerp(parkRest,hand.position-wrist,Phase(parkLift,0,.19f)),angle);
        }

        IEnumerator InjectionEncounter(){
            InSequence=true;
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var beam=player.flashlight;
            bool wasOn=beam.enabled;
            float fov=view.fieldOfView,brightness=beam.intensity;
            var monster=crawler.transform;
            var oldPos=monster.position;
            var oldRot=monster.rotation;
            var elmRest=elm?elm.rotation:Quaternion.identity;
            var outside=new GameObject("Injection window audio").AddGameAudio();
            outside.transform.position=new Vector3(16.2f,1.6f,26.9f);
            outside.spatialBlend=.66f;
            outside.minDistance=5;
            // Let each growl trail over the next hit without inheriting its pitch.
            var voice=outside.gameObject.AddGameAudio();
            voice.spatialBlend=outside.spatialBlend;
            voice.minDistance=outside.minDistance;
            voice.dopplerLevel=outside.dopplerLevel=0;
            var growlA=Resources.Load<AudioClip>("WardAudio/CrawlerIdleA");
            var growlC=Resources.Load<AudioClip>("WardAudio/CrawlerIdleC");
            var impact=Resources.Load<AudioClip>("WardAudio/CrawlerImpact");
            var spill=outside.gameObject.AddComponent<Light>();
            spill.color=new Color(.61f,.75f,1);
            spill.range=6;
            spill.intensity=.85f;
            var thud=Resources.Load<AudioClip>("Foley/HeavyHitB");
            var fractureSound=Resources.Load<AudioClip>("Foley/WindowShatter");
            var rush=Resources.Load<AudioClip>("Foley/WindowRush");
            var fall=Resources.Load<AudioClip>("Foley/HororaTumble");
            var roll=Resources.Load<AudioClip>("WardAudio/Trolley");
            var clank=Resources.Load<AudioClip>("PatientEscape/Rail");
            var slide=Resources.Load<AudioClip>("Doors/LockerOpen");
            var exit=body.position;
            void Shot(Vector3 eye,Vector3 at,float lens,float tilt=0){
                cam.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye)*Quaternion.Euler(0,0,tilt));
                view.fieldOfView=lens;
            }
            void Beam(Vector3 eye,Vector3 at,float intensity){
                beam.enabled=true;
                beam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
                beam.intensity=intensity;
            }
            try{
                player.SetCrouch(false);
                player.SetPlayerVisible(true);
                player.ShowEquipment(false);
                var first=cam.position;
                var look=cam.rotation;
                var turn=body.rotation;
                var start=body.position;
                var glass=new Vector3(15.80f,1.62f,26.87f);
                int knocks=0;
                voice.PlayOneShot(growlC,.48f);
                for(float t=0;t<1.98f;t+=Time.deltaTime){
                    if(knocks<3&&t>=knocks*.68f){
                        outside.pitch=1-.065f*knocks++;
                        outside.PlayOneShot(pharmacyImpact,.94f);
                        outside.PlayOneShot(thud,.82f);
                    }
                    float u=Phase(t,.08f,1.56f);
                    body.rotation=Quaternion.Slerp(turn,Quaternion.LookRotation(Vector3.ProjectOnPlane(glass-start,Vector3.up)),Phase(t,.13f,.97f));
                    var shoulder=start+new Vector3(-.76f,1.59f,.01f);
                    cam.position=Vector3.Lerp(first,shoulder,u);
                    cam.rotation=Quaternion.Slerp(look,Quaternion.LookRotation(glass-shoulder),u);
                    view.fieldOfView=Mathf.Lerp(fov,49,u);
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    yield return null;
                }

                // Stay in the aisle until clear of the second curtain, then arc into the near pane.
                var bend=new Vector3(13.68f,.013f,25.83f);
                var facing=Quaternion.Euler(0,90,0);
                float distance=Vector3.Distance(start,bend)+Vector3.Distance(bend,windowStand);
                float duration=distance/1.37f;
                player.UpdateGait(1.37f,false);
                // Entry from either door gives a different walk length. Land the final
                // thud just before the cut and let the last snarl carry into the tree shot.
                float beatGap=(duration-.21f)/Mathf.Max(1,Mathf.RoundToInt(duration/.78f));
                float callGap=(duration-.92f)/Mathf.Max(1,Mathf.RoundToInt((duration-.92f)/1.75f));
                float nextBeat=.07f,nextCall=0;
                bool high=true,firstGrowl=true;
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=t/duration;
                    if(t>=nextBeat){
                        outside.pitch=high?.94f:.83f;
                        outside.PlayOneShot(thud,Mathf.Lerp(.68f,.9f,u));
                        outside.PlayOneShot(impact,.57f);
                        high=!high;
                        nextBeat+=beatGap;
                    }
                    if(t>=nextCall){
                        voice.PlayOneShot(firstGrowl?growlA:growlC,Mathf.Lerp(.52f,.72f,u));
                        firstGrowl=!firstGrowl;
                        nextCall+=Mathf.Max(1.35f,callGap);
                    }
                    float k=Vector3.Distance(start,bend)/distance;
                    var point=Vector3.Lerp(start,bend,u/k)+Vector3.Lerp(Vector3.zero,windowStand-bend,(u-k)/(1-k));
                    var walk=Vector3.Slerp((bend-start).normalized,(windowStand-bend).normalized,Phase(u,k-.1f,k+.11f));
                    body.SetPositionAndRotation(point,Quaternion.Slerp(Quaternion.LookRotation(walk),facing,Phase(u,.77f,1)));
                    Shot(new Vector3(16.91f-.38f*u,1.76f,27.03f),body.position+Vector3.up*1.39f,40+9*u);
                    Beam(body.position+Vector3.up*1.24f,glass+Vector3.down*.38f,wasOn?2.5f:0);
                    yield return null;
                }
                body.SetPositionAndRotation(windowStand,facing);
                player.UpdateGait(0,false);
                player.SetPlayerVisible(false);
                var eyePos=new Vector3(15.56f,1.64f,26.87f);
                var tree=new Vector3(20.84f,0,27.08f);
                var slamFacing=Quaternion.Euler(0,164,0);
                monster.SetPositionAndRotation(tree,slamFacing);
                crawler.BeginScare();
                crawler.RoarAtDoor();
                outside.transform.position=new Vector3(19.74f,1.96f,27.18f);
                spill.intensity=2.7f;
                var growl=Resources.Load<AudioClip>("WardAudio/CrawlerIdleB");
                var away=-(slamFacing*Vector3.forward);
                // Two distinct beats. Step back, compress, spring, then buckle against the bark.
                for(int blow=0;blow<2;blow++){
                    float launch=blow==0?.99f:1.37f;
                    float strike=launch+.19f;
                    float stride=blow==0?.77f:1.09f;
                    bool planted=false,hit=false;
                    crawler.Backpedal();
                    for(float t=0;t<strike+.54f;t+=Time.deltaTime){
                        if(!planted&&t>=.54f){
                            planted=true;
                            crawler.RoarAtDoor();
                            outside.pitch=.89f-.08f*blow;
                            outside.PlayOneShot(growl,.43f);
                        }
                        if(!hit&&t>=strike){
                            hit=true;
                            outside.pitch=.94f-.09f*blow;
                            outside.PlayOneShot(thud,.98f);
                            outside.PlayOneShot(impact,.86f);
                            outside.PlayOneShot(pharmacyImpact,.66f);
                        }
                        float jolt=Mathf.Max(0,t-strike);
                        float snap=Mathf.InverseLerp(launch,strike,t);
                        float coil=Phase(t,.42f,launch-.13f)*(1-Phase(snap,0,.56f));
                        float drive=Phase(snap,0,.88f)*(1-Phase(jolt,0,.09f));
                        float recoil=Phase(jolt,0,.09f)*(1-Phase(jolt,.09f,.49f));
                        float vibration=Mathf.Sin(jolt*38)*Mathf.Exp(-jolt*8);
                        float pull=stride*Phase(t,0,.64f)*(1-snap*snap)+.21f*recoil;
                        monster.position=tree+away*pull+Vector3.up*(-.102f*coil+.026f*drive+.036f*vibration);
                        crawler.WindUp(coil,drive,recoil,0);
                        if(elm)elm.rotation=Quaternion.AngleAxis(-3.8f*vibration,monster.right)*elmRest;
                        var aim=tree+new Vector3(0,.58f,.22f+.19f*pull+.042f*vibration);
                        Shot(eyePos,aim,(blow==0?43-14*Phase(t,0,1.63f):29-4*Phase(t,0,1.4f))+3*vibration,1.9f*vibration);
                        Beam(eyePos,aim,16);
                        yield return null;
                    }
                }
                if(elm)elm.rotation=elmRest;
                opening.Begin(player,ArrivalDialogue.Scene.WindowCrawler);
                player.SetPlayerVisible(false);
                while(opening.BlocksInput)yield return null;
                var ready=monster.rotation;
                var toward=Quaternion.LookRotation(Vector3.ProjectOnPlane(eyePos-tree,Vector3.up));
                outside.pitch=1;
                outside.PlayOneShot(growl,.68f);
                for(float t=0;t<1.28f;t+=Time.deltaTime){
                    monster.rotation=Quaternion.Slerp(ready,toward,Phase(t,.05f,.42f));
                    float crouch=Phase(t,.74f,1.22f);
                    monster.position=tree+Vector3.down*.13f*crouch;
                    crawler.WindUp(crouch,0,0,Phase(t,.01f,.29f));
                    Shot(eyePos,tree+Vector3.up*.56f,26-6*Phase(t,0,1.25f));
                    yield return null;
                }
                crawler.BeginScare();
                // The rush includes the roar and a long room tail. Trigger glass on contact.
                cues.PlayOneShot(rush,1);
                sujinFx=new SujinDistortion(view);
                var contact=glass+new Vector3(.54f,-.61f,0);
                const float dash=.87f;
                for(float t=0;t<dash;t+=Time.deltaTime){
                    float u=t/dash;
                    float spring=Mathf.InverseLerp(.58f,1,u);
                    var pos=Vector3.Lerp(tree,contact,.63f*u+.37f*u*u);
                    float loaded=1-Phase(u,0,.14f);
                    pos.y=Mathf.Lerp(tree.y,contact.y,1-(1-spring)*(1-spring))-.13f*loaded;
                    monster.SetPositionAndRotation(pos,toward*Quaternion.Euler(-11*spring,0,0));
                    crawler.WindUp(loaded,.37f*Phase(spring,0,.7f),0,1);
                    var target=pos+Vector3.up*.57f;
                    Shot(eyePos,target,20+46*u*u);
                    Beam(eyePos,target,Mathf.Lerp(14,.5f,u));
                    sujinFx.Set(0,.62f*Phase(u,.77f,1),t,target);
                    yield return null;
                }
                monster.SetPositionAndRotation(contact,toward*Quaternion.Euler(-11,0,0));
                crawler.RoarAtDoor();
                cues.PlayOneShot(fractureSound,1);
                for(float t=0;t<.43f;t+=Time.deltaTime){
                    Shader.SetGlobalFloat(fracture,Mathf.Min(1,.3f+t*9));
                    var shock=Mathf.Exp(-8*Mathf.Max(0,t-.056f));
                    crawler.WindUp(0,.37f*(1-Phase(t,0,.16f)),.21f*Phase(t,0,.08f),1);
                    Shot(eyePos+new Vector3(-.39f*Phase(t,0,.25f),.058f*shock*Mathf.Sin(73*t),.041f*shock*Mathf.Cos(97*t)),
                        glass,69+13*shock,shock*12*Mathf.Cos(t*66));
                    cam.rotation*=Quaternion.Euler(5.4f*Mathf.Cos(84*t)*shock,4.6f*Mathf.Sin(69*t)*shock,0);
                    sujinFx.Set(0,1-Phase(t,.065f,.43f),t,glass,Mathf.Clamp01(.04f+t*3.2f));
                    Beam(cam.position,glass,.31f);
                    yield return null;
                }
                ReleaseSujinFx();
                Shader.SetGlobalFloat(fracture,1);
                player.SetPlayerVisible(true);
                spill.transform.position=new Vector3(14.85f,1.75f,25.93f);
                spill.intensity=1.04f;
                tumble=new HororaTumble(player);
                bool landed=false,bumped=false;
                parkCard.gameObject.SetActive(false);
                appealSheet.gameObject.SetActive(false);
                var seat=new Vector3(14.99f,.013f,26.32f);
                const float seated=1.48f;
                for(float t=0;t<seated;t+=Time.deltaTime){
                    tumbleTime=t;
                    float skid=Phase(t,0,.54f);
                    body.SetPositionAndRotation(Vector3.Lerp(windowStand,seat,skid),Quaternion.Euler(0,90-56*skid,0));
                    if(t<.33f)monster.position=contact+new Vector3(.42f*t,-13*t*t,0);
                    else if(crawler.gameObject.activeSelf)crawler.EndScare();
                    if(!landed&&t>=.34f){
                        landed=true;
                        cues.PlayOneShot(fall,.85f);
                        cues.PlayOneShot(roll,.68f);
                    }
                    if(!bumped&&t>=.92f){
                        bumped=true;
                        cues.PlayOneShot(clank,.8f);
                        cues.PlayOneShot(pharmacyImpact,.65f);
                        cues.PlayOneShot(slide,.68f);
                    }
                    SlideChest(t);
                    float shock=Mathf.Max(0,t-.92f);
                    float shake=Mathf.Sin(61*shock)*Mathf.Exp(-9*shock);
                    var at=body.position+Vector3.up*(.93f-.27f*skid)-Vector3.forward*(.39f*skid);
                    var eye=new Vector3(13.1f,1.42f-.38f*skid,26.24f);
                    Shot(eye,at,58,3*shake);
                    Beam(eye,at,.56f);
                    yield return null;
                }
                SlideChest(6);
                // Stay seated facing the window until the player finishes all three lines.
                tumbleTime=seated;
                var reactionEye=new Vector3(15.46f,1.16f,27.36f);
                var reactionAim=seat+new Vector3(-.17f,.73f,-.31f);
                Shot(reactionEye,reactionAim,43);
                Beam(reactionEye,reactionAim,.31f);
                opening.Begin(player,ArrivalDialogue.Scene.WindowFall);
                while(opening.BlocksInput)yield return null;
                for(float t=seated;t<3.1f;t+=Time.deltaTime){
                    tumbleTime=t;
                    var rise=Phase(t,1.87f,2.97f);
                    var eye=reactionEye+new Vector3(-.08f,.43f,.45f)*rise;
                    var at=Vector3.Lerp(reactionAim,seat+Vector3.up*1.32f,rise);
                    Shot(eye,at,43+9*rise);
                    Beam(eye,at,.31f);
                    yield return null;
                }
                tumble=null;
                // The open tray enters the side shot before Horora finishes turning.
                appealSheet.gameObject.SetActive(true);
                parkCard.gameObject.SetActive(true);
                parkRest=parkCard.position;
                var pickup=new Vector3(parkRest.x+.14f,.013f,parkRest.z+.36f);
                var approach=Quaternion.LookRotation(pickup-seat);
                var south=Quaternion.Euler(0,180,0);
                var from=body.rotation;
                for(float t=0;t<1.68f;t+=Time.deltaTime){
                    body.rotation=Quaternion.Slerp(from,approach,Phase(t,0,.75f));
                    if(t>=.59f&&!parkGlow.activeSelf)parkGlow.SetActive(true);
                    float focus=Phase(t,.46f,1.27f);
                    var eye=Vector3.Lerp(new Vector3(13.2f,1.51f,26.64f),new Vector3(13.91f,1.33f,25.98f),focus);
                    var at=Vector3.Lerp(seat+Vector3.up*1.24f,parkRest+Vector3.up*.05f,focus);
                    Shot(eye,at,53-16*focus);
                    Beam(eye,at,.56f);
                    yield return null;
                }
                for(float t=0;t<1.23f;t+=Time.deltaTime){
                    float u=Phase(t,.15f,.97f);
                    player.UpdateGait(t>.12f&&t<.97f?1.04f:0,false);
                    var rot=Quaternion.Slerp(approach,south,Phase(t,.67f,1.08f));
                    body.SetPositionAndRotation(Vector3.Lerp(seat,pickup,u),rot);
                    Shot(new Vector3(13.48f,1.34f,25.4f),Vector3.Lerp(parkRest,body.position+Vector3.up*1.02f,.55f),54);
                    yield return null;
                }
                exit=pickup;
                parkGlow.SetActive(false);
                var close=new Vector3(parkRest.x-.32f,1.16f,parkRest.z+.125f);
                for(float t=0;t<2.12f;t+=Time.deltaTime){
                    parkReach=Phase(t,0,.73f);
                    parkLift=Phase(t,.86f,1.72f);
                    var aim=Vector3.Lerp(parkRest,body.TransformPoint(.085f,1.21f,.343f),parkLift);
                    var eye=Vector3.Lerp(close,body.TransformPoint(.37f,1.46f,.008f),parkLift);
                    Shot(eye,aim,37-16*parkLift);
                    Beam(eye,aim,.25f);
                    yield return null;
                }
                // The card is in her hand. Show its front before the first line.
                HasParkBadge=true;
                PlayItemPickup();
                appealGlow.SetActive(true);
                if(ReadControls){PlayerPrefs.SetInt(parkBadgeKey,1);PlayerPrefs.Save();}
                opening.Begin(player,ArrivalDialogue.Scene.ParkBadge);
                while(opening.BlocksInput){
                    if(opening.Line>=2){
                        Shot(body.TransformPoint(-.45f,1.51f,.82f),body.TransformPoint(.015f,1.32f,.065f),39);
                        Beam(cam.position,head.position,.27f);
                    }
                    yield return null;
                }
                for(float t=0;t<.39f;t+=Time.deltaTime){
                    parkReach=1-Phase(t,0,.39f);
                    if(t>.19f)parkCard.gameObject.SetActive(false);
                    yield return null;
                }
                for(float t=0;t<1.05f;t+=Time.deltaTime){
                    var at=appealSheet.position;
                    Shot(at+new Vector3(-.14f,.59f,.26f),at,43-5*Phase(t,0,1));
                    Beam(cam.position,at,.46f);
                    yield return null;
                }
            }finally{
                ReleaseSujinFx();
                if(elm)elm.rotation=elmRest;
                tumble=null;
                parkReach=parkLift=0;
                if(crawler.gameObject.activeSelf)crawler.EndScare();
                monster.SetPositionAndRotation(oldPos,oldRot);
                RestoreInjectionRoom(HasParkBadge);
                Destroy(outside.gameObject);
                player.Teleport(exit);
                player.yaw=180;
                body.rotation=Quaternion.Euler(0,180,0);
                player.pitch=36;
                player.ShowEquipment(true);
                beam.intensity=brightness;
                beam.enabled=wasOn;
                view.fieldOfView=fov;
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }
    }
}

