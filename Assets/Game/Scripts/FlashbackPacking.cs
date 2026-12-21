using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        enum HomeTarget { None=-1, Cutters, Bar, Torch, Cheese, Display, Fridge, Door, Mochi, Computer, Mirror }
        readonly Renderer[] supplies=new Renderer[4];
        Renderer wallDisplay;
        Component roomSelection;
        GameObject cheeseGlint;
        bool exploring,fridgeOpen;
        float grabbing;
        Vector3 grabAt;
        // On the rack, the left-to-right order differs from the quick slots.
        internal bool HasSlot(int slot)=>!InFlashback||!supplies[2-slot].gameObject.activeSelf;
        void StowRoomEquipment(){
            if(player.Tool!=0)player.ToggleEquipment(player.Tool);
            if(player.TorchEquipped)player.SetRoomTorch(false);
        }

        void PlaceSupplies(){
            // Reuse the actual Rodin inventory meshes and their authored metre scale.
            Renderer Display(Renderer source,Vector3 point,Quaternion pose){
                var copy=Instantiate(source.gameObject,bedroom,false);
                copy.SetActive(true);
                copy.layer=0;
                var model=copy.GetComponent<Renderer>();
                model.enabled=true;
                copy.transform.localPosition=point;
                copy.transform.localRotation=pose*source.transform.localRotation;
                copy.transform.localScale=source.transform.lossyScale;
                model.SetPropertyBlock(null);
                return model;
            }
            var front=Quaternion.Euler(0,-90,0);
            supplies[0]=Display(player.cutters.GetComponentInChildren<MeshRenderer>(true),new Vector3(-1.912f,1.08f,.12f),front);
            supplies[1]=Display(player.crowbar.GetComponentInChildren<MeshRenderer>(true),new Vector3(-1.912f,.95f,-.42f),front);
            supplies[2]=Display(player.torchParts[0],room.Torch+new Vector3(-.08f,.026f,0),Quaternion.Euler(0,12,-90));
            var wedge=Resources.Load<GameObject>("Cheese/Wedge").GetComponentInChildren<MeshRenderer>();
            supplies[3]=Display(wedge,room.Cheese,Quaternion.Euler(0,-22,0));
            var cheese=new Material(supplies[2].sharedMaterial);
            cheese.SetTexture("_BaseMap",Resources.Load<Texture2D>("Cheese/Gold"));
            supplies[3].sharedMaterial=cheese;
            var prop=Instantiate(Resources.Load<GameObject>("Flashback/DisplayMachete"),bedroom,false);
            prop.transform.localPosition=new Vector3(-1.913f,1.302f,-.15f);
            wallDisplay=prop.GetComponentInChildren<MeshRenderer>();
            var finish=new Material(supplies[1].sharedMaterial);
            finish.SetTexture("_BaseMap",Resources.Load<Texture2D>("Flashback/DisplayFinish"));
            wallDisplay.sharedMaterial=finish;
            foreach(var model in new[]{supplies[0],supplies[1],wallDisplay})
                PickupSparkle(model.transform,model.bounds.center+Vector3.right*.05f);
            PickupSparkle(supplies[2].transform,supplies[2].bounds.center);
            cheeseGlint=PickupSparkle(supplies[3].transform,supplies[3].bounds.center,false);
        }
        HomeTarget LookForSupplies(){
            var pos=player.transform.position;
            var view=player.view;
            // Use the camera heading even as Horora turns into a left or right step.
            var facing=Quaternion.Euler(0,player.yaw,0)*Vector3.forward;
            float best=float.PositiveInfinity;
            HomeTarget result=HomeTarget.None;
            void Candidate(HomeTarget target,Vector3 point,float radius){
                var flat=Vector3.ProjectOnPlane(point-pos,Vector3.up);
                if(flat.magnitude>radius||Vector3.Dot(facing,flat.normalized)<.20f)return;
                var v=view.WorldToViewportPoint(point);
                if(v.z<=0)return;
                float cost=new Vector2((v.x-.5f)*view.aspect,v.y-.5f).magnitude;
                if(cost>=best)return;
                best=cost;result=target;
            }
            bool ready=true;
            for(int i=0;i<supplies.Length;i++){
                if(!supplies[i].gameObject.activeSelf)continue;
                ready=false;
                if(i==3&&!fridgeOpen)continue;
                Candidate((HomeTarget)i,supplies[i].bounds.center,i==3?1.42f:1.17f);
            }
            Candidate(HomeTarget.Display,wallDisplay.bounds.center,1.17f);
            Candidate(HomeTarget.Mochi,room.Mochi,1.45f);
            // Stay on the mirror side of the fridge and its open door.
            var atMirror=room.Mirror.InverseTransformPoint(pos);
            if(Mathf.Abs(atMirror.x)<.34f&&atMirror.z<0&&facing.x>.55f)
                Candidate(HomeTarget.Mirror,room.Mirror.position+Vector3.up*1.13f,1.19f);
            if(HasSlot(0)){
                float x=Mathf.Clamp(bedroom.InverseTransformPoint(pos).x,-1.22f,.12f);
                Candidate(HomeTarget.Computer,bedroom.TransformPoint(x,1.12f,1.4f),1.45f);
            }
            if(!fridgeOpen&&supplies[3].gameObject.activeSelf)
                Candidate(HomeTarget.Fridge,bedroom.TransformPoint(1.25f,.76f,-.94f),1.18f);
            if(ready)Candidate(HomeTarget.Door,bedroom.TransformPoint(.1f,1.12f,-1.96f),1.28f);
            return result;
        }
        IEnumerator PackForHospital(){
            player.yaw=-90;
            player.pitch=10;
            player.transform.rotation=Quaternion.Euler(0,-90,0);
            player.view.fieldOfView=66;
            player.PlaceCamera(1);
            yield return Shot(.38f,u=>blackout=1-Mathf.SmoothStep(0,1,u));
            while(true){
                exploring=true;
                yield return null;
                if(paused||Time.frameCount==resumeFrame||Keyboard.current==null)continue;
                player.MoveInRoom();
                if(HasSlot(0)&&Down(Key.Digit1))player.SetRoomTorch(!player.TorchEquipped);
                for(int slot=1;slot<3;slot++)
                    if(HasSlot(slot)&&Down(Key.Digit1+slot))player.ToggleEquipment(slot);
                if(Down(Key.F))player.ToggleEquipment(0);
                var target=LookForSupplies();
                roomSelection=target switch{
                    HomeTarget.Bar or HomeTarget.Cutters or HomeTarget.Torch or HomeTarget.Cheese
                        =>supplies[(int)target].GetComponent<MeshFilter>(),
                    HomeTarget.Display=>wallDisplay.GetComponent<MeshFilter>(),
                    HomeTarget.Fridge=>room.FridgeDoor,
                    HomeTarget.Door=>room.ExitDoor,
                    HomeTarget.Mochi=>room.MochiSkin,
                    HomeTarget.Computer=>room.Computer,
                    HomeTarget.Mirror=>room.MirrorFrame,
                    _=>null
                };
                roomPrompt=target switch{
                    HomeTarget.None=>null,
                    HomeTarget.Display=>PromptAction.Inspect,
                    HomeTarget.Mochi=>PromptAction.Pet,
                    HomeTarget.Computer=>PromptAction.Broadcast,
                    HomeTarget.Mirror=>PromptAction.Pose,
                    HomeTarget.Door or HomeTarget.Fridge=>PromptAction.Open,
                    _=>PromptAction.Pickup
                };
                if(target==HomeTarget.None||!Down(Key.E))continue;
                roomPrompt=null;
                roomSelection=null;
                exploring=false;
                player.StopLocomotion();
                if(target==HomeTarget.Computer){
                    opening.Begin(player,ArrivalDialogue.Scene.Broadcast);
                    while(opening.BlocksInput)yield return null;
                    player.PlaceCamera(1);
                    continue;
                }
                if(target is HomeTarget.Mochi or HomeTarget.Mirror){
                    int tool=player.Tool;
                    bool torch=player.TorchEquipped,lit=player.lightOn;
                    float lens=player.view.fieldOfView;
                    StowRoomEquipment();
                    player.SetPlayerVisible(true);
                    if(target==HomeTarget.Mirror)yield return PoseAtMirror();
                    else yield return PetMochi();
                    player.view.fieldOfView=lens;
                    if(tool!=0)player.ToggleEquipment(tool);
                    if(torch){
                        player.SetRoomTorch(true);
                        player.flashlight.enabled=player.lightOn=lit;
                    }
                    player.PlaceCamera(1);
                    continue;
                }
                StowRoomEquipment();
                var from=player.transform.rotation;
                var facing=Quaternion.Euler(0,player.yaw,0);
                if(Quaternion.Angle(from,facing)>1f)
                    yield return Shot(.16f,u=>player.transform.rotation=Quaternion.Slerp(from,facing,Mathf.SmoothStep(0,1,u)));
                if(target==HomeTarget.Door)break;
                if(target==HomeTarget.Fridge){
                    yield return OpenCooler();
                }else{
                    if(target is HomeTarget.Bar or HomeTarget.Display or HomeTarget.Cutters or HomeTarget.Torch){
                        opening.Begin(player,target switch{
                            HomeTarget.Bar=>ArrivalDialogue.Scene.PackBar,
                            HomeTarget.Display=>ArrivalDialogue.Scene.DisplayOnly,
                            HomeTarget.Torch=>ArrivalDialogue.Scene.PackTorch,
                            _=>ArrivalDialogue.Scene.PackCutters
                        });
                        while(opening.BlocksInput)yield return null;
                    }
                    if(target!=HomeTarget.Display)yield return StowSupply((int)target);
                }
                player.PlaceCamera(1);
            }
        }
        enum MirrorPose { Peace, Wave }
        MirrorPose mirrorPose;
        float mirrorPoseTime=-1;
        IEnumerator PoseAtMirror(){
            var body=player.transform;
            var mirror=room.Mirror;
            var start=body.position;
            var turn=body.rotation;
            var stop=mirror.position-mirror.forward*.78f;
            stop.y=start.y;
            float distance=Vector3.Distance(start,stop);
            if(distance>.12f)player.Animate("Walk",.1f);
            yield return Shot(Mathf.Max(.24f,distance/1.35f),u=>{
                body.SetPositionAndRotation(Vector3.Lerp(start,stop,Mathf.SmoothStep(0,1,u)),
                    Quaternion.Slerp(turn,mirror.rotation,Mathf.SmoothStep(0,1,u)));
            });
            player.Animate("Idle",.12f);
            // Look into the real glass from just ahead of the character.
            var view=player.view;
            var reflection=mirror.GetComponent<DressingMirror>();
            reflection.CloseUp=true;
            view.transform.SetPositionAndRotation(mirror.position+Vector3.up*1.25f-mirror.forward*.41f,mirror.rotation);
            yield return Shot(2.45f,u=>{
                mirrorPoseTime=u;
                view.fieldOfView=Mathf.Lerp(49,43,Mathf.SmoothStep(0,1,u*2));
            });
            mirrorPoseTime=-1;
            reflection.CloseUp=false;
            mirrorPose=mirrorPose==MirrorPose.Peace?MirrorPose.Wave:MirrorPose.Peace;
            player.yaw=mirror.eulerAngles.y;
        }

        void PoseForReflection(){
            var body=player.transform;
            float u=mirrorPoseTime;
            float weight=Phase(u,0,.22f)*(1-Phase(u,.81f,1));
            if(weight<=0)return;
            bool waving=mirrorPose==MirrorPose.Wave;
            float wave=waving?Mathf.Sin(u*28)*.36f:0;
            float tilt=waving?-11:12;
            chest.rotation=Quaternion.AngleAxis(weight*(waving?10:-9),body.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(weight*tilt,body.forward)*head.rotation;
            var localHead=body.InverseTransformPoint(head.position);
            var wrist=localHead+(waving?new Vector3(.25f,-.035f+.014f*wave,.21f):new Vector3(.143f,-.076f,.166f));
            var along=body.TransformDirection(waving?.14f+wave:.18f,1,.04f).normalized;
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var palm=Quaternion.LookRotation(along,-body.right);
            var turn=palm*Quaternion.Inverse(basis)*hand.rotation;
            var arc=Mathf.Sin(weight*Mathf.PI);
            var goal=Vector3.Lerp(hand.position,body.TransformPoint(wrist),weight)+body.forward*(.19f*arc);
            PoseRightArm(goal,Quaternion.Slerp(hand.rotation,turn,weight),body.TransformDirection(.38f,-1,.14f));
            AlignRightWrist(arc,weight);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                bool curl=mirrorPose==MirrorPose.Peace&&i>=4;
                finger.localRotation=Quaternion.Slerp(finger.localRotation,curl?player.closedGrip[i]:Quaternion.identity,weight);
            }
            if(mirrorPose==MirrorPose.Peace){
                var normal=Vector3.Cross(along,-body.right).normalized;
                index.rotation=Quaternion.AngleAxis(12*weight,normal)*index.rotation;
                var middle=player.gripJoints[2];
                middle.rotation=Quaternion.AngleAxis(-12*weight,normal)*middle.rotation;
                // The tool grip leaves room for a handle. Fold the short
                // fingers into the palm and rest the thumb over them.
                var across=Vector3.Cross(along,normal).normalized;
                var joints=player.gripJoints;
                void Fold(int joint,float bend,float inward){
                    var rotation=Quaternion.AngleAxis(-inward*weight,along)
                               * Quaternion.AngleAxis(bend*weight,across);
                    joints[joint].rotation=rotation*joints[joint].rotation;
                }
                Fold(4,23,7);
                Fold(5,24,0);
                Fold(6,30,15);
                Fold(7,30,0);
                joints[8].rotation=Quaternion.AngleAxis(-14*weight,normal)
                                  *Quaternion.AngleAxis(9*weight,along)*joints[8].rotation;
            }
        }

        float mochiTime=-1;
        partial void PoseMochi(float seconds);
        IEnumerator PetMochi(){
            var body=player.transform;
            var start=body.position;
            var turn=body.rotation;
            var stand=bedroom.TransformPoint(-.95f,.012f,-1.19f);
            const float yaw=-134;
            var facing=Quaternion.Euler(0,yaw,0);
            room.SettleMochi();
            float distance=Vector3.Distance(start,stand);
            if(distance>.1f)player.Animate("Walk",.1f);
            yield return Shot(Mathf.Max(.4f,distance/1.45f),u=>{
                body.SetPositionAndRotation(Vector3.Lerp(start,stand,Mathf.SmoothStep(0,1,u)),
                    Quaternion.Slerp(turn,facing,Mathf.SmoothStep(0,1,u*1.5f)));
                RoomCamera(new Vector3(-1.68f,1.64f,-.18f),new Vector3(-1.21f,1.25f,-1.32f),49);
            });
            player.Animate("Idle",.15f);
            // Choose once per interaction. Hold the same reverse angle through the last stroke.
            if(Random.value<.5f)
                RoomCamera(new Vector3(-1.733f,1.484f,-1.762f),new Vector3(-1.05f,.991f,-1.306f),60);
            else
                RoomCamera(new Vector3(-.2894f,1.3958f,-1.5142f),new Vector3(-1.43f,1.2494f,-1.496f),60);
            bool purring=false;
            yield return Shot(6f,u=>{
                mochiTime=u*6;
                if(!purring&&mochiTime>=.5f){
                    RoomSound("Flashback/MochiPurr",.65f);
                    purring=true;
                }
            });
            mochiTime=-1;
            RoomCamera(new Vector3(-1.68f,1.64f,-.18f),new Vector3(-1.21f,1.16f,-1.32f),46);
            opening.Begin(player,ArrivalDialogue.Scene.PetMochi);
            while(opening.BlocksInput)yield return null;
            RoomSound("Flashback/MochiTrillMeow",.65f);
            // Frame Mochi beside the ponytail when the shoulder camera returns.
            player.yaw=yaw-16;
            player.pitch=22;
        }
        IEnumerator StowSupply(int i){
            var item=supplies[i];
            var target=item.bounds.center;
            var start=item.transform.position;
            var wrist=player.transform.TransformPoint(.22f,.96f,.26f);
            bool low=i>=2;
            player.Animate(i==3?"Crouch":"Interact",.13f);
            yield return Shot(.33f,u=>{
                grabbing=Mathf.SmoothStep(0,1,u);
                grabAt=target;
            });
            RoomSound(i<2?"Flashback/Unhook":"Doors/LockerCloseB",low?.16f:.35f);
            yield return Shot(.32f,u=>{
                float k=Mathf.SmoothStep(0,1,u);
                grabAt=Vector3.Lerp(target,wrist,k)+Vector3.up*(.065f*Mathf.Sin(Mathf.PI*u));
                item.transform.position=start+grabAt-target;
                grabbing=1-k;
            });
            item.gameObject.SetActive(false);
            PlayItemPickup((HomeTarget)i switch{
                HomeTarget.Cutters=>ItemView.Cutters,
                HomeTarget.Bar=>ItemView.Crowbar,
                HomeTarget.Torch=>ItemView.Torch,
                HomeTarget.Cheese=>ItemView.Cheese,
                _=>throw new System.ArgumentOutOfRangeException(nameof(i))
            },(HomeTarget)i==HomeTarget.Cheese?startingCheese:0);
            player.Animate("Idle",.17f);
            if(i==3){
                cheeseCount=startingCheese;
                opening.Begin(player,ArrivalDialogue.Scene.PackCheese);
                while(opening.BlocksInput)yield return null;
                RoomSound("Doors/LockerCloseA",.23f);
                yield return Shot(.46f,u=>room.SetFridge(1-Mathf.SmoothStep(0,1,u)));
                fridgeOpen=false;
            }
        }
        IEnumerator OpenCooler(){
            // Give the hinged leaf space before pulling it towards the camera.
            var body=player.transform;
            var from=body.position;
            var stop=bedroom.TransformPoint(.59f,.012f,-.51f);
            var turn=body.rotation;
            player.Animate("Walk",.1f);
            yield return Shot(.48f,u=>{
                float k=Mathf.SmoothStep(0,1,u);
                body.position=Vector3.Lerp(from,stop,k);
                body.rotation=Quaternion.Slerp(turn,Quaternion.Euler(0,112,0),k);
                RoomCamera(new Vector3(.26f,1.28f,-.18f),new Vector3(1.32f,.54f,-.94f),54);
            });
            player.Animate("Crouch",.14f);
            RoomSound("Doors/LockerOpen",.28f);
            yield return Shot(.94f,u=>{
                room.SetFridge(Mathf.SmoothStep(0,1,(u-.26f)/.74f));
                grabAt=bedroom.TransformPoint(room.FridgeHandle);
                grabbing=Mathf.SmoothStep(0,1,u*4)*Mathf.SmoothStep(0,1,(1-u)*3);
            });
            player.Animate("Idle",.2f);
            player.yaw=112;player.pitch=29;
            fridgeOpen=true;
            cheeseGlint.SetActive(true);
        }
        IEnumerator LeaveBedroom(){
            var body=player.transform;
            player.SetPlayerVisible(true);
            var from=body.position;
            var turn=body.rotation;
            var stand=bedroom.TransformPoint(.02f,.014f,-1.52f);
            RoomCamera(new Vector3(-.92f,1.52f,-.34f),new Vector3(.05f,1.13f,-1.95f),54);
            player.Animate("Walk",.08f);
            yield return Shot(Mathf.Max(.28f,Vector3.Distance(from,stand)/1.36f),u=>{
                body.position=Vector3.Lerp(from,stand,u);
                body.rotation=Quaternion.Slerp(turn,Quaternion.Euler(0,180,0),Mathf.SmoothStep(0,1,u*2));
            });
            player.Animate("Interact",.1f);
            RoomSound("Doors/ClinicOpenB",.48f);
            yield return Shot(1.02f,u=>{
                room.SetDoor(Mathf.SmoothStep(0,1,(u-.31f)/.69f));
                grabAt=bedroom.TransformPoint(room.DoorHandle);
                grabbing=Mathf.SmoothStep(0,1,u*3.3f)*Mathf.SmoothStep(0,1,(.78f-u)*3);
            });
            player.Animate("Walk",.12f);
            yield return Shot(1.42f,u=>{
                body.position=Vector3.Lerp(stand,bedroom.TransformPoint(.1f,.013f,-3.19f),u);
                if(bedroomMusic){
                    float z=bedroom.InverseTransformPoint(body.position).z;
                    float progress=Mathf.InverseLerp(-1.52f,-2.04f,z);
                    bedroomMusic.volume=bedroomGain*Mathf.SmoothStep(1,0,progress);
                    if(progress>=1)StopMusic(ref bedroomMusic);
                }
                blackout=Mathf.SmoothStep(0,1,(u-.46f)/.54f);
            });
            Destroy(supplies[3].sharedMaterial);
            Destroy(wallDisplay.sharedMaterial);
            System.Array.Clear(supplies,0,supplies.Length);
        }
        void PoseInRoom(){
            bool usingEquipment=exploring||(opening.Active&&opening.Current==ArrivalDialogue.Scene.Broadcast);
            if(usingEquipment&&player.TorchEquipped){
                player.SupportTorch();
                player.AimHospitalTorch();
            }
            else if(holdingMobile)PoseMobile();
            else player.PoseFreeArm();
            if(mochiTime>=0)PoseMochi(mochiTime);
            if(mirrorPoseTime>=0)PoseForReflection();
            if(usingEquipment&&player.Tool!=0)player.FitToolToHand();
            if(grabbing<=0)return;
            var body=player.transform;
            var fingerAxis=(index.position+little.position)*.5f-hand.position;
            var aim=(grabAt-arm.position).normalized;
            var rotation=Quaternion.FromToRotation(fingerAxis,aim)*hand.rotation;
            PoseRightArm(Vector3.Lerp(hand.position,grabAt-aim*.076f,grabbing),
                         Quaternion.Slerp(hand.rotation,rotation,grabbing),body.TransformDirection(.6f,-1,-.3f));
            AlignRightWrist(0,grabbing);
        }
    }
}
