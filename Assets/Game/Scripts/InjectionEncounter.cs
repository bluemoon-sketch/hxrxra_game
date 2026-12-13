using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string parkBadgeKey=checkpoint+".park117";
        public bool HasParkBadge {get;private set;}
        Texture2D parkArt;
        Material parkPrint;
        Transform medicineChest,parkCard;
        readonly Transform[] trays=new Transform[4];
        GameObject parkGlow;
        float parkReach,parkLift;
        Vector3 parkRest;
        static readonly Vector3 windowStand=new(15.31f,.013f,26.88f);
        static readonly Vector3 cartStart=new(14.57f,0,25.61f),cartEnd=new(14.34f,0,24.98f);
        static readonly float[] extensions={.17f,.105f,.24f,.38f};
        static readonly int fracture=Shader.PropertyToID("_InjectionFracture");

        void PrepareInjectionRoom(){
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
        }

        void ReleaseInjectionRoom(){
            Shader.SetGlobalFloat(fracture,0);
            if(parkPrint)Destroy(parkPrint);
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
            parkCard.localPosition=new Vector3(.025f,.681f,.111f+trays[3].localPosition.z);
            parkCard.localRotation=Quaternion.Euler(90,174,0);
        }
        void RestoreInjectionRoom(bool done){
            HasParkBadge=done;
            SlideChest(done?6:0);
            parkCard.gameObject.SetActive(!done);
            parkGlow.SetActive(false);
            Shader.SetGlobalFloat(fracture,done?1:0);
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
            chest.rotation=Quaternion.AngleAxis(27*bend,body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(parkReach*18,body.right)*head.rotation;
            var target=Vector3.Lerp(parkRest,body.TransformPoint(.085f,1.21f,.343f),parkLift);
            var angle=body.rotation*Quaternion.Euler(90-61*parkLift,-6,0);
            var palm=Quaternion.LookRotation(angle*Vector3.up,angle*Vector3.left);
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var wrist=palm*new Vector3(.037f,0,-.151f)+Vector3.up*.012f;
            float arc=Mathf.Sin(Mathf.PI*parkReach);
            PoseRightArm(Vector3.Lerp(hand.position,target+wrist,parkReach)+Vector3.up*(.22f*arc),
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,parkReach),
                body.TransformDirection(.65f,-1,-.32f));
            AlignRightWrist(arc,parkReach);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                finger.localRotation=Quaternion.Slerp(finger.localRotation,player.closedGrip[i],parkReach*(i>=8?.62f:.24f));
            }
            if(parkLift>0)parkCard.SetPositionAndRotation(hand.position-wrist,angle);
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
            var outside=new GameObject("Injection window audio").AddComponent<AudioSource>();
            outside.transform.position=new Vector3(16.2f,1.6f,26.9f);
            outside.spatialBlend=.66f;
            outside.minDistance=5;
            var spill=outside.gameObject.AddComponent<Light>();
            spill.color=new Color(.61f,.75f,1);
            spill.range=6;
            spill.intensity=.85f;
            var thud=Resources.Load<AudioClip>("Foley/HeavyHitB");
            var fractureSound=Resources.Load<AudioClip>("Foley/WindowFracture");
            var rush=Resources.Load<AudioClip>("PatientEscape/Rush");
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
                for(float t=0;t<1.98f;t+=Time.deltaTime){
                    if(knocks<3&&t>=knocks*.68f){
                        outside.pitch=1-.065f*knocks++;
                        outside.PlayOneShot(pharmacyImpact,.94f);
                        outside.PlayOneShot(thud,.82f);
                    }
                    float u=Phase(t,.08f,1.56f);
                    body.rotation=Quaternion.Slerp(turn,Quaternion.LookRotation(Vector3.ProjectOnPlane(glass-start,Vector3.up)),Phase(t,.13f,.97f));
                    var shoulder=start+new Vector3(-.64f,1.54f,-.30f);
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
                outside.pitch=1;
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=t/duration;
                    float k=Vector3.Distance(start,bend)/distance;
                    var point=Vector3.Lerp(start,bend,u/k)+Vector3.Lerp(Vector3.zero,windowStand-bend,(u-k)/(1-k));
                    var walk=Vector3.Slerp((bend-start).normalized,(windowStand-bend).normalized,Phase(u,k-.1f,k+.11f));
                    body.SetPositionAndRotation(point,Quaternion.Slerp(Quaternion.LookRotation(walk),facing,Phase(u,.77f,1)));
                    Shot(new Vector3(16.91f-.38f*u,1.76f,26.86f),body.position+Vector3.up*1.39f,40+9*u);
                    Beam(body.position+Vector3.up*1.24f,glass+Vector3.down*.38f,wasOn?2.5f:0);
                    yield return null;
                }
                body.SetPositionAndRotation(windowStand,facing);
                player.UpdateGait(0,false);
                player.SetPlayerVisible(false);
                var eyePos=new Vector3(15.56f,1.64f,26.87f);
                var tree=new Vector3(20.86f,.04f,27.38f);
                var slamFacing=Quaternion.Euler(0,171,0);
                monster.SetPositionAndRotation(tree,slamFacing);
                crawler.BeginScare();
                crawler.RoarAtDoor();
                spill.transform.position=new Vector3(19.52f,2.42f,27.24f);
                spill.intensity=2.7f;
                // A slow recoil, a much shorter blow and a dead stop against the trunk.
                int blows=0;
                for(float t=0;t<3.1f;t+=Time.deltaTime){
                    float phase=t%1.05f;
                    float hit=Phase(phase,.39f,.56f);
                    float back=Phase(phase,0,.39f)-hit;
                    float jolt=Mathf.Max(0,phase-.56f);
                    if(blows<3&&t>=.56f+blows*1.05f){
                        outside.pitch=.81f+blows++*.055f;
                        outside.PlayOneShot(thud,.77f);
                        outside.PlayOneShot(pharmacyImpact,.5f);
                    }
                    monster.position=tree+new Vector3(0,.14f*back,.63f*back+.09f*Mathf.Sin(jolt*34)*Mathf.Exp(-jolt*8));
                    monster.rotation=slamFacing*Quaternion.AngleAxis(-17*back+7*hit,Vector3.right);
                    var aim=tree+new Vector3(0,.52f,.04f);
                    Shot(eyePos,aim,47-21*Phase(t,0,2.64f),.44f*Mathf.Sin(jolt*50)*Mathf.Exp(-9*jolt));
                    Beam(eyePos,aim,15);
                    yield return null;
                }
                opening.Begin(player,ArrivalDialogue.Scene.WindowCrawler);
                player.SetPlayerVisible(false);
                while(opening.BlocksInput)yield return null;
                var ready=monster.rotation;
                var toward=Quaternion.LookRotation(Vector3.ProjectOnPlane(eyePos-tree,Vector3.up));
                outside.pitch=1;
                outside.PlayOneShot(Resources.Load<AudioClip>("WardAudio/CrawlerIdleB"),.68f);
                for(float t=0;t<1.28f;t+=Time.deltaTime){
                    monster.rotation=Quaternion.Slerp(ready,toward,Phase(t,.05f,.42f));
                    Shot(eyePos,tree+Vector3.up*.48f,26-6*Phase(t,0,1.25f));
                    yield return null;
                }
                crawler.BeginScare();
                outside.PlayOneShot(pharmacyRoar,.83f);
                cues.PlayOneShot(rush,.76f);
                var contact=glass+new Vector3(.49f,-.43f,0);
                const float dash=.87f;
                for(float t=0;t<dash;t+=Time.deltaTime){
                    float u=t/dash;
                    float spring=Mathf.InverseLerp(.58f,1,u);
                    var pos=Vector3.Lerp(tree,contact,.63f*u+.37f*u*u);
                    pos.y=Mathf.Lerp(tree.y,contact.y,1-(1-spring)*(1-spring));
                    monster.SetPositionAndRotation(pos,toward*Quaternion.Euler(-13*Mathf.Sin(spring*Mathf.PI),0,0));
                    var target=pos+Vector3.up*.48f;
                    Shot(eyePos,target,20+46*u*u);
                    Beam(eyePos,target,Mathf.Lerp(14,.76f,u));
                    yield return null;
                }
                monster.position=contact;
                crawler.RoarAtDoor();
                cues.PlayOneShot(fractureSound,1);
                cues.PlayOneShot(pharmacyImpact,.95f);
                for(float t=0;t<.26f;t+=Time.deltaTime){
                    Shader.SetGlobalFloat(fracture,Mathf.Min(1,.3f+t*9));
                    var shock=Mathf.Exp(-9*t);
                    Shot(eyePos+new Vector3(-.33f*Phase(t,0,.26f),.074f*shock*Mathf.Sin(87*t),.048f*shock*Mathf.Cos(113*t)),
                        glass,71,shock*8*Mathf.Cos(t*66));
                    yield return null;
                }
                Shader.SetGlobalFloat(fracture,1);
                player.SetPlayerVisible(true);
                spill.transform.position=new Vector3(14.85f,1.75f,25.93f);
                spill.intensity=1.04f;
                tumble=new HororaTumble(player);
                bool landed=false,bumped=false,opened=false;
                var seat=new Vector3(14.99f,.013f,26.32f);
                for(float t=0;t<3.1f;t+=Time.deltaTime){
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
                    if(!opened&&t>1.31f){opened=true;parkGlow.SetActive(true);}
                    float shock=Mathf.Max(0,t-.92f);
                    float shake=Mathf.Sin(61*shock)*Mathf.Exp(-9*shock);
                    float focus=Phase(t,.54f,1.51f);
                    var at=Vector3.Lerp(body.position+Vector3.up*(.93f-.34f*skid),parkCard.position+Vector3.up*.05f,focus);
                    var eye=Vector3.Lerp(new Vector3(13.1f,1.42f,26.24f),new Vector3(13.91f,1.33f,25.98f),focus);
                    Shot(eye,at,58-21*focus,3*shake);
                    Beam(eye,at,.56f);
                    yield return null;
                }
                tumble=null;
                SlideChest(6);
                parkRest=parkCard.position;
                var pickup=new Vector3(parkRest.x+.14f,.013f,parkRest.z+.41f);
                var approach=Quaternion.LookRotation(pickup-seat);
                var south=Quaternion.Euler(0,180,0);
                var from=body.rotation;
                for(float t=0;t<1.23f;t+=Time.deltaTime){
                    float u=Phase(t,.15f,.97f);
                    player.UpdateGait(t>.12f&&t<.97f?1.04f:0,false);
                    var rot=Quaternion.Slerp(Quaternion.Slerp(from,approach,Phase(t,0,.32f)),south,Phase(t,.67f,1.08f));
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
            }finally{
                tumble=null;
                parkReach=parkLift=0;
                if(crawler.gameObject.activeSelf)crawler.EndScare();
                monster.SetPositionAndRotation(oldPos,oldRot);
                RestoreInjectionRoom(HasParkBadge);
                Destroy(outside.gameObject);
                player.Teleport(exit);
                player.yaw=180;
                body.rotation=Quaternion.Euler(0,180,0);
                player.pitch=18;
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

