using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public Transform receiver;
        public Light phoneLamp;
        public AudioSource phoneRing;
        public LineRenderer phoneCord;

        Transform head,chest;
        Vector3 cradle;
        Quaternion wristRest=Quaternion.identity,elbowRest=Quaternion.identity;
        // Index through little finger (base, tip), then thumb. The handle is wider than a closed fist.
        static readonly float[] phoneCurl={.82f,.72f, .875f,.65f, .93f,.58f, .985f,.51f, 0f,.55f};
        float ringStart,grasp,lift;
        public bool Ringing {get;private set;}

        void CacheRightArmRest(){
            foreach(var skin in player.visual.GetComponentsInChildren<SkinnedMeshRenderer>()){
                var bones=skin.bones;
                int a=System.Array.IndexOf(bones,arm),e=System.Array.IndexOf(bones,elbow),h=System.Array.IndexOf(bones,hand);
                if(a<0||e<0||h<0)continue;
                var bind=skin.sharedMesh.bindposes;
                wristRest=(bind[e]*bind[h].inverse).rotation;
                elbowRest=(bind[a]*bind[e].inverse).rotation;
                break;
            }
        }

        void StartRinging(){
            ringStart=Time.time;
            cradle=receiver.localPosition;
            Ringing=true;
            phoneLamp.intensity=0;
            phoneLamp.enabled=true;
            if(phoneRing.clip)phoneRing.Play();
        }

        void PosePhone(){
            // Follow the recorded bell's attack and decay, including its silent tail.
            float t=phoneRing.isPlaying?phoneRing.time:(Time.time-ringStart)%3.1f;
            float pulse=Ringing?(1-Mathf.SmoothStep(0,1,(t-1.25f)/1.2f))*Mathf.Sin(t*93):0;
            // Only the receiver vibrates. Driving the lamp at the bell frequency aliases at 30/60 fps.
            phoneLamp.intensity=Mathf.SmoothStep(0,1,(Time.time-ringStart-.95f)/.55f)*Mathf.Lerp(.78f,.16f,lift);
            receiver.localPosition=cradle+Vector3.up*(.0025f*Mathf.Abs(pulse));
            receiver.localRotation=Quaternion.Euler(0,0,.95f*pulse);
            if(grasp<=0){UpdatePhoneCord();return;}

            var body=player.transform;
            chest.rotation=Quaternion.AngleAxis(19*grasp*(1-lift),body.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(6*lift,body.forward)*head.rotation;
            // Lower the torch away from her face as she leans over the counter.
            player.leftShoulder.rotation=Quaternion.AngleAxis(48*grasp,body.right)*player.leftShoulder.rotation;
            var ear=head.position+body.TransformDirection(.155f,.043f,.073f);
            var rest=receiver.position;
            var rotation=Quaternion.LookRotation(body.TransformDirection(0,.52f,.85f),body.right);
            receiver.position=Vector3.Lerp(rest,ear,lift)+body.TransformDirection(.066f,.08f,0)*Mathf.Sin(lift*Mathf.PI);
            receiver.rotation=Quaternion.Slerp(receiver.rotation,rotation,lift);

            // Close around the handle only after the palm has reached the cradle.
            float curl=Mathf.SmoothStep(0,1,(grasp-.58f)/.42f);
            for(int i=0;i<phoneCurl.Length;i++){
                var finger=player.gripJoints[i];
                var target=Quaternion.Slerp(Quaternion.identity,player.closedGrip[i],phoneCurl[i]);
                finger.localRotation=Quaternion.Slerp(finger.localRotation,target,curl);
            }
            var fingers=(index.position+little.position)*.5f-hand.position;
            var basis=Quaternion.LookRotation(fingers,index.position-little.position);
            // Keep the knuckles along the shaft while the hand rolls toward the cheek.
            var palm=Quaternion.AngleAxis(-15*lift-12*Mathf.Sin(lift*Mathf.PI),receiver.up)
                *Quaternion.AngleAxis(23*lift,receiver.right)
                *Quaternion.LookRotation(receiver.forward,-receiver.right);
            var wrist=receiver.TransformPoint(0,.002f,.001f)+palm*new Vector3(.026f,0,-.055f);
            float arc=Mathf.Sin(grasp*Mathf.PI);
            var reachPoint=Vector3.Lerp(hand.position,wrist,grasp)+Vector3.up*(.20f*arc);
            PoseRightArm(reachPoint,
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,grasp),
                body.TransformDirection(.66f,-1,-.20f));
            AlignRightWrist(arc,grasp);

            UpdatePhoneCord();
        }

        public void UpdatePhoneCord(){
            if(!receiver||!phoneCord)return;
            var phone=receiver.parent;
            // Keep a straight lead out of the housing even while the coils sag over the counter.
            var socket=phone.TransformPoint(-.059f,.022f,-.061f);
            var lead=socket-phone.right*.014f;
            var jack=receiver.TransformPoint(-.077f,-.023f,.001f);
            var slack=Vector3.down*(.24f*lift);
            var a=phone.TransformPoint(-.151f,.004f,-.105f)+slack*.45f;
            var b=Vector3.Lerp(phone.TransformPoint(-.127f,.006f,.074f),jack-phone.right*.08f+slack,lift);
            phoneCord.enabled=true;
            const int turns=24,samples=turns*14;
            phoneCord.positionCount=samples+2;
            phoneCord.SetPosition(0,socket);
            phoneCord.widthMultiplier=.0032f;
            var normal=phone.up;
            for(int i=0;i<=samples;i++){
                float u=i/(float)samples,v=1-u;
                var pos=v*v*v*lead+3*v*v*u*a+3*v*u*u*b+u*u*u*jack;
                var tangent=(v*v*(a-lead)+2*v*u*(b-a)+u*u*(jack-b)).normalized;
                normal=Vector3.ProjectOnPlane(normal,tangent).normalized;
                float phase=u*turns*2*Mathf.PI;
                float radius=.0051f*Mathf.SmoothStep(0,1,Mathf.Min(u,v)*12);
                pos+=radius*(normal*Mathf.Cos(phase)+Vector3.Cross(tangent,normal)*Mathf.Sin(phase));
                if(i<samples && pos.z>8.59f)pos.y=Mathf.Max(pos.y,phone.position.y+.003f);
                phoneCord.SetPosition(i+1,pos);
            }
        }

        internal void EaseRightWrist(bool swinging=false){
            if(!hand)return;
            // A zero arc preserves the grip or planted palm as the forearm rolls.
            float angle=Quaternion.Angle(hand.localRotation,wristRest);
            if(angle<=32)return;
            AlignRightWrist(0,Mathf.SmoothStep(0,1,Mathf.InverseLerp(32,90,angle)),swinging?0:118);
        }

        void AlignRightWrist(float arc,float weight,float upperRollLimit=50f){
            // Preserve the IK joint positions. Transfer axial twist up the arm so
            // opposing bone rotations cannot collapse the skin at the wrist.
            var held=hand.rotation;
            var fore=held*Quaternion.Inverse(wristRest);
            fore=Quaternion.FromToRotation(fore*hand.localPosition,hand.position-elbow.position)*fore;
            fore=Quaternion.Slerp(elbow.rotation,fore,weight);
            if(upperRollLimit>0){
                var upper=fore*Quaternion.Inverse(elbowRest);
                upper=Quaternion.FromToRotation(upper*elbow.localPosition,elbow.position-arm.position)*upper;
                arm.rotation=Quaternion.RotateTowards(arm.rotation,upper,upperRollLimit*weight);
                elbow.rotation=fore;
            }else{
                // Keep the authored shoulder pose. Share the twist between the elbow
                // and wrist so neither joint takes the full roll of the weapon.
                elbow.rotation=Quaternion.Slerp(elbow.rotation,fore,.5f);
            }
            hand.rotation=Quaternion.Slerp(held,fore*wristRest,.76f*arc);
        }

        IEnumerator ReceptionCall(){
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var phone=receiver.parent;
            var wide=view.fieldOfView;
            var initial=cam.position;
            var look=cam.rotation;
            var focus=phone.position+Vector3.up*.037f;
            // Follow the sound from the entrance, then cut in to the receiver.
            for(float t=0;t<.94f;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/.94f);
                cam.position=initial+new Vector3(.18f,.16f,1.12f)*u;
                cam.rotation=Quaternion.Slerp(look,Quaternion.LookRotation(focus-cam.position),u);
                view.fieldOfView=Mathf.Lerp(wide,33,u);
                yield return null;
            }
            cam.position=focus+new Vector3(.20f,.32f,-.46f);
            cam.LookAt(focus-Vector3.up*.041f);
            view.fieldOfView=39;
            yield return new WaitForSeconds(1f);
            // Return to Horora before her first line, keeping the ringing phone in frame.
            cam.position=body.position+new Vector3(.42f,1.54f,-1.37f);
            cam.LookAt(body.position+new Vector3(.05f,1.13f,.82f));
            view.fieldOfView=wide;
            opening.Begin(player,ArrivalDialogue.Scene.Ring);
            while(opening.Active)yield return null;

            yield return WalkToPhone();
            player.Animate("Idle",.15f);
            var callAngle=body.position+new Vector3(.88f,1.49f,.36f);
            var callFocus=body.position+new Vector3(.08f,1.32f,.04f);
            var close=body.position+new Vector3(.76f,1.55f,.02f);
            var target=body.position+new Vector3(.10f,1.21f,.31f);
            cam.position=close;cam.LookAt(target);
            view.fieldOfView=46;
            for(float t=0;t<.55f;t+=Time.deltaTime){
                grasp=Mathf.SmoothStep(0,1,t/.55f);
                yield return null;
            }
            grasp=1;
            Ringing=false;
            phoneRing.Stop();
            phoneRing.loop=false;
            for(float t=0;t<.78f;t+=Time.deltaTime){
                lift=Mathf.SmoothStep(0,1,t/.78f);
                cam.position=Vector3.Lerp(close,callAngle,lift);
                cam.LookAt(Vector3.Lerp(target,callFocus,lift));
                yield return null;
            }
            lift=1;
            cam.position=callAngle;cam.LookAt(callFocus);
            opening.Begin(player,ArrivalDialogue.Scene.Call);
            while(opening.Active)yield return null;

            yield return SweatReaction(3f);
            opening.Begin(player,ArrivalDialogue.Scene.CallContinued);
            while(opening.Active)yield return null;

            for(float t=0;t<1.05f;t+=Time.deltaTime){
                lift=1-Mathf.SmoothStep(0,1,t/.68f);
                grasp=1-Mathf.SmoothStep(0,1,(t-.68f)/.37f);
                if(t>.84f)SetDoor(1-Mathf.Pow((t-.84f)/.21f,3));
                cam.position=Vector3.Lerp(close,callAngle,lift);
                cam.LookAt(Vector3.Lerp(target,callFocus,lift));
                yield return null;
            }
            grasp=lift=0;
            receiver.SetLocalPositionAndRotation(cradle,Quaternion.identity);
            UpdatePhoneCord();
            phoneLamp.enabled=false;
            yield return EntranceSlam();
            view.fieldOfView=wide;
        }

        IEnumerator SweatReaction(float duration,float sideOffset=.066f){
            var view=player.view;
            var overlay=new GameObject("Horora reaction",typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(transform,false);
            overlay.renderMode=RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder=opening.canvas.sortingOrder;
            var drop=new GameObject("Sweat drop",typeof(RawImage)).GetComponent<RawImage>();
            drop.transform.SetParent(overlay.transform,false);
            drop.raycastTarget=false;
            drop.texture=Resources.Load<Texture2D>("HororaSweat");
            var rect=drop.rectTransform;
            // Pop into view, hang for a beat, then slide down Horora's hair.
            for(float t=0;t<duration;t+=Time.deltaTime){
                float pop=Mathf.SmoothStep(0,1.14f,t/.16f)-.14f*Mathf.SmoothStep(0,1,(t-.16f)/.13f);
                float slide=Mathf.SmoothStep(0,1,(t/duration-.16f)/.8f);
                float stretch=1+.12f*Mathf.Sin(slide*Mathf.PI);
                var point=head.position-view.transform.right*(sideOffset+.014f*slide)
                    +view.transform.up*Mathf.Lerp(.235f,.119f,slide);
                rect.anchorMin=rect.anchorMax=view.WorldToViewportPoint(point);
                rect.anchoredPosition=Vector2.zero;
                rect.sizeDelta=new Vector2(.064f/stretch,.1f*stretch)*(view.pixelHeight*pop);
                drop.color=new Color(1,1,1,Mathf.SmoothStep(0,1,(duration-t)/.38f));
                yield return null;
            }
            Destroy(overlay.gameObject);
        }

        GameObject entranceBoards;
        Material boardTimber;
        AudioClip slam;
        void PrepareEntranceBoards(){
            slam=Resources.Load<AudioClip>("Foley/EntranceSlam");
            entranceBoards=Instantiate(Resources.Load<GameObject>("OutsideBoards"),grounds.transform,false);
            entranceBoards.SetActive(false);
            entranceBoards.transform.position=new Vector3(0,0,-.96f);
            boardTimber=sceneAssets.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            boardTimber.SetTexture("_BaseMap",Resources.Load<Texture2D>("WeatheredFir"));
            boardTimber.SetFloat("_Smoothness",.14f);
            entranceBoards.GetComponentInChildren<MeshRenderer>(true).sharedMaterial=boardTimber;
            // Local spill from the EXIT sign keeps the timber readable with the torch off.
            var spill=new GameObject("Exit sign spill").AddComponent<Light>();
            spill.transform.SetParent(entranceBoards.transform,false);
            spill.transform.position=new Vector3(0,2.62f,.56f);
            spill.transform.LookAt(new Vector3(0,1.23f,-.96f));
            spill.type=LightType.Spot;
            spill.spotAngle=117;
            spill.innerSpotAngle=71;
            spill.range=3.8f;
            spill.intensity=.85f;
            spill.color=new Color(.62f,.94f,.85f);
        }
        void SealEntrance(){
            SetDoor(0);
            entranceBoards.SetActive(true);
        }

        IEnumerator EntranceSlam(){
            SealEntrance();
            cues.PlayOneShot(slam,.91f);
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var start=cam.position;
            var look=cam.rotation;
            var stand=body.position;
            var door=new Vector3(0,1.29f,-.71f);
            var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(door-body.position,Vector3.up));
            var beam=player.flashlight;
            // Stay at the counter for the impact. Let her turn before revealing the boards.
            for(float t=0;t<1.22f;t+=Time.deltaTime){
                float jolt=Mathf.Exp(-10*t)*Mathf.Sin(73*t);
                flinch=.34f*Mathf.SmoothStep(0,1,t/.15f)*(1-Mathf.SmoothStep(0,1,(t-.15f)/.42f));
                float turn=Mathf.SmoothStep(0,1,(t-.14f)/.66f);
                body.position=stand-Vector3.forward*(.19f*Mathf.SmoothStep(0,1,t/.24f));
                body.rotation=Quaternion.Slerp(Quaternion.identity,facing,turn);
                float pull=Mathf.SmoothStep(0,1,t/.7f);
                cam.position=Vector3.Lerp(start,body.position+new Vector3(.82f,1.71f,.44f),pull)+Vector3.up*(.049f*jolt);
                var shoulder=Quaternion.LookRotation(body.position+Vector3.up*1.34f-cam.position);
                cam.rotation=Quaternion.Slerp(Quaternion.Slerp(look,shoulder,pull),
                    Quaternion.LookRotation(door-Vector3.right*1.65f-cam.position),Mathf.SmoothStep(0,1,(t-.39f)/.64f));
                beam.enabled=player.lightOn&&turn>.32f;
                beam.transform.SetPositionAndRotation(body.position+Vector3.up*1.38f,body.rotation*Quaternion.Euler(8*(1-turn),0,0));
                yield return null;
            }
            flinch=0;
            body.rotation=facing;
            // Match her eyeline from the aisle. Leave time for the silhouette to read without UI.
            for(float t=0;t<1.44f;t+=Time.deltaTime){
                float u=1-Mathf.Pow(1-t/1.44f,3);
                cam.position=Vector3.Lerp(new Vector3(1.06f,1.54f,3.76f),new Vector3(.49f,1.37f,2.92f),u);
                cam.LookAt(door-Vector3.up*.18f);
                view.fieldOfView=Mathf.Lerp(43,39,u);
                yield return null;
            }
            opening.Begin(player,ArrivalDialogue.Scene.Barricade);
            while(opening.Active)yield return null;
        }

        static readonly Vector3 counter03=new(3.57f,.013f,8.28f);
        void FinishReceptionCall(bool save){
            EnterFirstFloor(counter03,-65,17);
            if(save)SaveEntry(Checkpoint.AfterCall);
        }
        void ResumeFirstFloor(int id){
            // The patient breaks the corridor exit. The clinic connecting door stays open.
            if(PatientGimmickCleared)emergencyLink.Swing(1,-1);
            if(enteredGenerator)generatorDoor.Swing(1,-1);
            if(id==Checkpoint.UpstairsGate){
                var gate=stairGate.transform;
                EnterFirstFloor(gate.TransformPoint(0,.03f,-1.1f),gate.eulerAngles.y,5);
            }else if(id==Checkpoint.Generator){
                EnterFirstFloor(generatorDoor.transform.TransformPoint(0,0,1.21f),-12,7);
            }else if(id==Checkpoint.Storage){
                // Stand clear of the fallen door and look back at the breach.
                if(wardenGone)EnterFirstFloor(storageDoor.transform.TransformPoint(-.72f,0,3.6f),164,12);
                else EnterFirstFloor(storageDoor.transform.TransformPoint(0,0,1.25f),-26,8);
            }else if(id==Checkpoint.PharmacyNote){
                EnterFirstFloor(new Vector3(10.12f,.025f,2.58f),90,17);
            }else if(id==Checkpoint.GuardKey){
                EnterFirstFloor(new Vector3(-11.85f,.025f,28.65f),0,10);
            }else if(id==Checkpoint.AfterExamKey){
                dispensaryEntrance.Swing(1,1);
                var bench=labProps[basin].parent;
                EnterFirstFloor(bench.TransformPoint(.13f,.025f,-1.24f),bench.eulerAngles.y,12);
            }else{
                var door=emergencyLink.transform;
                EnterFirstFloor(door.position-door.forward*.95f,door.eulerAngles.y,5);
            }
        }

        void EnterFirstFloor(Vector3 position,float yaw,float pitch){
            open=true;
            SealEntrance();
            UpdatePhoneCord();
            if(!inside)SetAtmosphere(true);
            player.Teleport(position);
            player.yaw=yaw;
            player.pitch=pitch;
            player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            player.flashlight.enabled=player.lightOn;
            player.ShowEquipment(true);
            Physics.SyncTransforms();
            player.PlaceCamera(1);
            InSequence=false;
            RefreshMapPickup();
        }

        IEnumerator WalkToPhone(){
            var body=player.transform;
            var cam=player.view.transform;
            // Cut past the benches. One walk cycle contains two footfalls.
            var walk=player.animationPlayer["Walk"];
            const float speed=1.12f;
            float distance=1.5f*walk.length*1.125f;
            float duration=distance/speed;
            var start=counter03+new Vector3(.87f,0,-.49f).normalized*distance;
            var facing=Quaternion.LookRotation(counter03-start);
            player.Animate("Walk",.08f);
            walk.time=0;
            walk.speed=speed/1.125f;
            player.flashlight.enabled=player.lightOn;
            for(float t=0;t<duration;t+=Time.deltaTime){
                float u=t/duration;
                var turn=Quaternion.Slerp(facing,Quaternion.identity,Mathf.SmoothStep(0,1,(u-.54f)/.46f));
                body.SetPositionAndRotation(Vector3.Lerp(start,counter03,u),turn);
                cam.position=Vector3.Lerp(start,counter03,.32f+.68f*u)+new Vector3(.65f,1.69f,-1.83f);
                cam.LookAt(Vector3.Lerp(body.position+Vector3.up*1.19f,receiver.position,.48f));
                player.flashlight.transform.SetPositionAndRotation(body.position+Vector3.up*1.28f,turn*Quaternion.Euler(12,0,0));
                yield return null;
            }
            body.SetPositionAndRotation(counter03,Quaternion.identity);
            player.flashlight.enabled=false;
        }
    }
}
