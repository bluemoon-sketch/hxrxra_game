using System.Collections;
using UnityEngine;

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
            phoneLamp.enabled=true;
            if(phoneRing.clip)phoneRing.Play();
        }

        void PosePhone(){
            // Follow the recorded bell's attack and decay, including its silent tail.
            float t=phoneRing.isPlaying?phoneRing.time:(Time.time-ringStart)%3.1f;
            float pulse=Ringing?(1-Mathf.SmoothStep(0,1,(t-1.25f)/1.2f))*Mathf.Sin(t*93):0;
            phoneLamp.intensity=Mathf.Lerp(.62f+.29f*Mathf.Abs(pulse),.16f,lift);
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
            var socket=phone.TransformPoint(-.043f,.022f,-.061f);
            var jack=receiver.TransformPoint(-.077f,-.023f,.001f);
            var slack=Vector3.down*(.24f*lift);
            var a=phone.TransformPoint(-.151f,.004f,-.105f)+slack;
            var b=Vector3.Lerp(phone.TransformPoint(-.127f,.006f,.074f),jack-phone.right*.08f+slack,lift);
            phoneCord.enabled=true;
            phoneCord.positionCount=241;
            phoneCord.widthMultiplier=.0032f;
            var normal=phone.up;
            for(int i=0;i<phoneCord.positionCount;i++){
                float u=i/(phoneCord.positionCount-1f),v=1-u;
                var pos=v*v*v*socket+3*v*v*u*a+3*v*u*u*b+u*u*u*jack;
                var tangent=(v*v*(a-socket)+2*v*u*(b-a)+u*u*(jack-b)).normalized;
                normal=Vector3.ProjectOnPlane(normal,tangent).normalized;
                float phase=u*48*Mathf.PI;
                float radius=.0051f*Mathf.SmoothStep(0,1,Mathf.Min(u,v)*12);
                pos+=radius*(normal*Mathf.Cos(phase)+Vector3.Cross(tangent,normal)*Mathf.Sin(phase));
                if(pos.z>8.59f)pos.y=Mathf.Max(pos.y,phone.position.y+.003f);
                phoneCord.SetPosition(i,pos);
            }
        }

        void AlignRightWrist(float arc,float weight){
            // Preserve the IK joint positions. Transfer axial twist up the arm so
            // opposing bone rotations cannot collapse the skin at the wrist.
            var held=hand.rotation;
            var fore=held*Quaternion.Inverse(wristRest);
            fore=Quaternion.FromToRotation(fore*hand.localPosition,hand.position-elbow.position)*fore;
            fore=Quaternion.Slerp(elbow.rotation,fore,weight);
            var upper=fore*Quaternion.Inverse(elbowRest);
            upper=Quaternion.FromToRotation(upper*elbow.localPosition,elbow.position-arm.position)*upper;
            arm.rotation=Quaternion.RotateTowards(arm.rotation,upper,50*weight);
            elbow.rotation=fore;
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
                cam.position=initial+new Vector3(.76f,.16f,1.12f)*u;
                cam.rotation=Quaternion.Slerp(look,Quaternion.LookRotation(focus-cam.position),u);
                view.fieldOfView=Mathf.Lerp(wide,33,u);
                yield return null;
            }
            cam.position=focus+new Vector3(.20f,.32f,-.46f);
            cam.LookAt(focus-Vector3.up*.041f);
            view.fieldOfView=39;
            yield return new WaitForSeconds(.4f);
            // Return to Horora before her first line, keeping the ringing phone in frame.
            FramePhoneApproach(0);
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

            for(float t=0;t<1.05f;t+=Time.deltaTime){
                lift=1-Mathf.SmoothStep(0,1,t/.68f);
                grasp=1-Mathf.SmoothStep(0,1,(t-.68f)/.37f);
                cam.position=Vector3.Lerp(close,callAngle,lift);
                cam.LookAt(Vector3.Lerp(target,callFocus,lift));
                yield return null;
            }
            grasp=lift=0;
            receiver.SetLocalPositionAndRotation(cradle,Quaternion.identity);
            phoneLamp.enabled=false;
            view.fieldOfView=wide;
        }

        static readonly Vector3 counter03=new(3.57f,.013f,8.28f);
        void FinishReceptionCall(bool save){
            open=true;
            SetDoor(1);
            UpdatePhoneCord();
            if(!inside)SetAtmosphere(true);
            player.Teleport(counter03);
            player.yaw=-65;
            player.pitch=17;
            player.transform.rotation=Quaternion.Euler(0,player.yaw,0);
            player.flashlight.enabled=player.lightOn;
            player.ShowEquipment(true);
            Physics.SyncTransforms();
            player.PlaceCamera(1);
            InSequence=false;
            RefreshMapPickup();
            if(save)SaveEntry(afterCallCheckpoint);
        }

        void FramePhoneApproach(float walk){
            var cam=player.view.transform;
            var origin=player.transform.position;
            // Clear the right entrance leaf before pulling back to the tracking shot.
            var k=Mathf.SmoothStep(0,1,walk);
            cam.position=origin+Vector3.Lerp(new Vector3(.42f,1.54f,-1.37f),new Vector3(.65f,1.69f,-1.83f),k);
            cam.LookAt(origin+Vector3.Lerp(new Vector3(.05f,1.13f,.82f),new Vector3(.12f,1.19f,.34f),k));
        }
        IEnumerator WalkToPhone(){
            var body=player.transform;
            var start=body.position;
            // Through the aisle between the two rows, around the east end of the back bench.
            Vector3[] route={
                new(2.14f,.013f,4.63f),new(5.63f,.013f,5.07f),
                new(5.98f,.013f,6.94f),new(4.24f,.013f,7.89f),counter03
            };
            const float speed=1.63f;
            player.Animate("Walk",.12f);
            player.animationPlayer["Walk"].speed=speed/1.125f;
            player.flashlight.enabled=player.lightOn;
            foreach(var point in route){
                var facing=Quaternion.LookRotation(point-body.position);
                while(body.position!=point){
                    body.position=Vector3.MoveTowards(body.position,point,speed*Time.deltaTime);
                    float left=Vector3.Distance(body.position,route[^1]);
                    var turn=Quaternion.Slerp(Quaternion.identity,facing,Mathf.SmoothStep(0,1,left/.74f));
                    body.rotation=Quaternion.RotateTowards(body.rotation,turn,305*Time.deltaTime);
                    FramePhoneApproach(Vector3.Distance(start,body.position)/1.35f);
                    player.flashlight.transform.SetPositionAndRotation(body.position+Vector3.up*1.28f,body.rotation*Quaternion.Euler(12,0,0));
                    yield return null;
                }
            }
            body.rotation=Quaternion.identity;
            player.flashlight.enabled=false;
        }
    }
}
