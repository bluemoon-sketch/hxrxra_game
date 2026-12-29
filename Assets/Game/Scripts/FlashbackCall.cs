using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        float mobileLift,screenTouch,handVibration;
        Vector3 touchPoint;
        bool holdingMobile;
        Vector3? mobileSubject;
        internal bool HoldingMobile=>holdingMobile;
        SkinnedMeshRenderer mobileSkin;
        int mobileGrip=-1;
        static readonly int GripSpace=Shader.PropertyToID("_GripSpace");
        static readonly int TapJoint=Shader.PropertyToID("_TapJoint");
        MaterialPropertyBlock gripShading;

        void SetGripSpace(Matrix4x4 matrix,float tap=0){
            if(!mobileSkin)return;
            gripShading??=new MaterialPropertyBlock();
            mobileSkin.GetPropertyBlock(gripShading);
            gripShading.SetMatrix(GripSpace,matrix);
            // Centre of the thumb pad in handset millimetres, after the arm IK.
            Vector3 pad=tap>0?matrix.MultiplyPoint3x4(hand.position+hand.rotation*new Vector3(.015f,.030f,-.023f))*1000:Vector3.zero;
            gripShading.SetVector(TapJoint,new Vector4(pad.x,pad.y,pad.z,tap));
            mobileSkin.SetPropertyBlock(gripShading);
        }

        void SetMobileGrip(bool held){
            holdingMobile=held;
            player.RelaxLeftHand(!held&&!player.TorchEquipped);
            if(held&&!mobileSkin){
                foreach(var skin in player.visual.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!skin.sharedMesh)continue;
                    int key=skin.sharedMesh.GetBlendShapeIndex("MobileGrip");
                    if(key<0)continue;
                    mobileSkin=skin;
                    mobileGrip=key;
                    break;
                }
            }
            if(mobileSkin)mobileSkin.SetBlendShapeWeight(mobileGrip,held?100:0);
            if(!held)SetGripSpace(Matrix4x4.zero);
        }

        void RoomCamera(Vector3 localEye,Vector3 localTarget,float lens){
            var view=player.view;
            view.transform.position=bedroom.TransformPoint(localEye);
            view.transform.LookAt(bedroom.TransformPoint(localTarget));
            view.fieldOfView=lens;
        }

        void PhoneCloseup(float u){
            var cell=mobile.transform;
            var cam=player.view;
            // The bedroom grip is closer to the face. Zoom from a fixed point
            // in front of the fringe instead of starting inside the head.
            float distance=InFlashback?.20f:.224f;
            cam.transform.position=cell.TransformPoint(.026f,.013f,-distance);
            cam.transform.LookAt(cell.position+cell.right*.003f);
            cam.fieldOfView=InFlashback?Mathf.Lerp(70,56,u):51;
        }
        IEnumerator TouchScreen(Vector3 button,System.Action pressed,string sound){
            touchPoint=mobile.transform.InverseTransformPoint(button);
            yield return Shot(.45f,u=>screenTouch=Mathf.SmoothStep(0,1,u));
            pressed();
            RoomSound("Flashback/"+sound,.38f);
            yield return new WaitForSeconds(.074f);
            yield return Shot(.34f,u=>screenTouch=1-Mathf.SmoothStep(0,1,u));
        }

        IEnumerator BedroomCall(){
            mobile=FlashbackPhone.Create(bedroom);
            SetMobileGrip(true);
            mobileLift=0;
            yield return Shot(1.75f,u=>{
                blackout=1-Mathf.SmoothStep(0,1,u*2);
                RoomCamera(Vector3.Lerp(new Vector3(1.10f,1.69f,-1.285f),new Vector3(.83f,1.56f,-1.12f),u),
                    new Vector3(-.20f,1.20f,.32f),65-9*u);
            });
            mobile.Ring();
            mobileAudio.clip=Resources.Load<AudioClip>("Flashback/MobileRing");
            mobileAudio.loop=true;
            mobileAudio.volume=.41f;
            mobileAudio.Play();
            yield return Shot(.91f,u=>{
                mobileLift=Mathf.SmoothStep(0,1,u);
                handVibration=1-u;
            });
            yield return Shot(2.05f,u=>PhoneCloseup(Mathf.SmoothStep(0,1,u)));
            yield return TouchScreen(mobile.AnswerPoint,()=>{
                mobileAudio.Stop();mobileAudio.loop=false;mobileAudio.volume=1;
                mobile.Answer();
            },"Connect");
            yield return new WaitForSeconds(.32f);
            yield return TouchScreen(mobile.SpeakerPoint,mobile.Speaker,"Speaker");
            yield return new WaitForSeconds(.65f);

            opening.Begin(player,ArrivalDialogue.Scene.MobileCall);
            // Hold the front three-quarter shot with the cat clear of Horora's phone.
            var callEye=bedroom.TransformPoint(.56f,1.51f,1.27f);
            var callAngle=bedroom.rotation*Quaternion.Euler(9.353f,-155.85f,-4.236f);
            while(opening.BlocksInput){
                if(opening.Line<7){
                    player.view.transform.SetPositionAndRotation(callEye,callAngle);
                    player.view.fieldOfView=44;
                }else if(opening.Line<10){
                    // Horora's reaction to the kidnapping. Keep the phone clear of the portrait.
                    RoomCamera(new Vector3(-.88f,1.49f,.76f),new Vector3(.19f,1.31f,-.045f),43);
                }else{
                    RoomCamera(new Vector3(1.03f,1.75f,1.12f),new Vector3(.18f,1.25f,-.225f),48);
                }
                yield return null;
            }
            PhoneCloseup(1);
            yield return new WaitForSeconds(.28f);
            yield return TouchScreen(mobile.EndPoint,mobile.HangUp,"Disconnect");
            yield return new WaitForSeconds(.48f);
            mobile.ScreenOff();
            bedroomMusic=MusicLoop(bedroom.gameObject,"Flashback/BedroomMusic",0);
            yield return Shot(.87f,u=>{
                if(bedroomMusic)bedroomMusic.volume=bedroomGain*Mathf.SmoothStep(0,1,u);
                mobileLift=1-Mathf.SmoothStep(0,1,u);
                RoomCamera(new Vector3(.18f,1.50f,.81f),new Vector3(-.066f,1.27f,-.19f),39-5*u);
            });
            SetMobileGrip(false);
            mobile.gameObject.SetActive(false);
            opening.Begin(player,ArrivalDialogue.Scene.GetReady);
            while(opening.BlocksInput)yield return null;
            yield return Shot(.32f,u=>blackout=Mathf.SmoothStep(0,1,u));
        }

        void PoseMobile(){
            var body=player.transform;
            var wrist=player.leftPalm;
            float sway=.0016f*Mathf.Sin(Time.time*2.2f);
            var cell=mobile.transform;
            // In the bedroom the phone faces Horora. Bring the handset closer
            // and guide the elbow out so the cuff follows the palm in profile.
            // The hospital camera still aims outward at its original target.
            var reading=InFlashback;
            var raised=reading?new Vector3(-.022f,1.283f,.343f):new Vector3(-.037f,1.257f,.378f);
            var center=Vector3.Lerp(new Vector3(-.095f,1.067f,.267f),raised,mobileLift);
            center+=new Vector3(handVibration*.002f*Mathf.Sin(92*Time.time),sway,0);
            cell.SetPositionAndRotation(body.TransformPoint(center),body.rotation*Quaternion.Euler(Mathf.Lerp(63,reading?26:23,mobileLift),3,5));
            if(!reading)
                cell.rotation=Quaternion.Slerp(cell.rotation,Quaternion.LookRotation((mobileSubject??roster.position)-cell.position),mobileLift);
            // Angle the head slightly toward the handset in the left hand.
            head.rotation=Quaternion.AngleAxis(-2.8f*mobileLift,body.up)
                         *Quaternion.AngleAxis(13*mobileLift,body.right)*head.rotation;
            player.FitTails(mobileLift);
            // Match the MobileGrip shape in handset space. The lens markers
            // give a stable palm frame even when the torch prop is disabled.
            var basisInHand=Quaternion.LookRotation(player.torchAim.position-player.torchLens.position,
                                                    player.torchLens.position-wrist.position);
            var along=cell.TransformDirection(.53f,.72f,.45f).normalized;
            var across=cell.TransformDirection(.72f,-.53f,0).normalized;
            var basisOnPhone=Quaternion.LookRotation(across,.060f*along+.027f*Vector3.Cross(along,across));
            var hold=basisOnPhone*Quaternion.Inverse(basisInHand)*wrist.rotation;
            var pole=Vector3.Lerp(new Vector3(-.8f,-1,-.12f),new Vector3(reading?-.76f:-.55f,-1,-.12f),mobileLift);
            SolveArm(player.leftShoulder,player.leftElbow,wrist,cell.TransformPoint(-.060f,-.095f,-.006f),
                     hold,body.TransformDirection(pole));
            player.AlignLeftWrist();
            if(screenTouch>0)PoseMobileTap(cell,body);
            SetGripSpace(cell.worldToLocalMatrix,screenTouch);
        }

        void PoseMobileTap(Transform cell,Transform body){
            var joints=player.gripJoints;
            for(int i=0;i<8;i++)
                joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,i<2?Quaternion.identity:player.closedGrip[i],screenTouch*.94f);
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var point=Quaternion.LookRotation(cell.forward-cell.right*.92f,-cell.right+cell.up*.24f);
            var delta=point*Quaternion.Inverse(basis);
            var fingertip=joints[1].position+(joints[1].position-index.position)*.86f;
            // Contact is on the pad, offset from the last joint's center line.
            var goal=cell.TransformPoint(touchPoint+new Vector3(.0098f,.0026f,-.0034f))-delta*(fingertip-hand.position);
            // Keep the curled fingers clear of the lower bezel on the way in and out.
            var approach=Vector3.Lerp(hand.position,goal,screenTouch)
                         +(.105f*body.up-.018f*cell.forward)*Mathf.Sin(screenTouch*Mathf.PI);
            PoseRightArm(approach,Quaternion.Slerp(hand.rotation,delta*hand.rotation,screenTouch),body.TransformDirection(.52f,-1,-.28f));
            AlignRightWrist(0,screenTouch);
        }
    }
}
