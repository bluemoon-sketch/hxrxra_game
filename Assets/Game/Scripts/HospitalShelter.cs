using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Ponyeo {
    public sealed partial class HospitalTour {
        public Texture2D hidePrompt;
        public Transform[] lockers;
        Transform nearLocker,lockerPivot;
        Transform cachedLockerHinge;
        Transform LockerHinge(Transform unit){
            if(!cachedLockerHinge||cachedLockerHinge.parent!=unit)cachedLockerHinge=unit.Find("Hinge");
            return cachedLockerHinge;
        }
        public bool Hidden {get;private set;}
        internal bool Sheltering=>lockerPivot!=null;
        public bool CanHide=>nearLocker;
        bool leaveLocker;
        float shelterFill;
        public bool TryLocker(bool use){
            nearLocker=null;
            if(WardenBattle)return false;
            if(player.Busy||player.Crouched||InSequence)return false;
            foreach(var unit in lockers){
                if(!unit.gameObject.activeInHierarchy)continue;
                var p=unit.InverseTransformPoint(player.transform.position);
                if(Mathf.Abs(p.x)>.425f||p.z>-.53f||p.z< -1.53f||Mathf.Abs(p.y)>.18f)continue;
                // The entry animation turns the body. Judge the approach by the camera.
                if(!LockerHinge(unit))continue;
                var sight=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
                if(Vector3.Dot(sight,unit.forward)<.55f)continue;
                if(Physics.Linecast(player.transform.position+Vector3.up,unit.TransformPoint(0,1,-.42f),1,QueryTriggerInteraction.Ignore))continue;
                var from=player.transform.position+Vector3.up;
                var to=unit.TransformPoint(.21f,1,-.93f);
                if(Physics.SphereCast(from,.21f,to-from,out _,Vector3.Distance(from,to),1,QueryTriggerInteraction.Ignore))continue;
                nearLocker=unit;
                if(use)StartCoroutine(Shelter(unit));
                return true;
            }
            return false;
        }
        public void ExitLocker(){if(Hidden)leaveLocker=true;}
        IEnumerator Shelter(Transform unit){
            // Sample the room and intervening doors before the automatic walk.
            var witness=LockerWitness(unit);
            InSequence=true;nearLocker=null;leaveLocker=false;
            var motor=player.GetComponent<CharacterController>();
            const float enterSpeed=1.5f;
            player.ShowEquipment(false);
            var body=player.transform;var view=player.view.transform;
            player.SetPlayerVisible(true);
            var origin=body.position;var rotation=body.rotation;
            var initial=view.position;var initialLook=view.rotation;
            var front=unit.TransformPoint(.21f,.018f,-1.02f);
            var insidePoint=unit.TransformPoint(0,.018f,.015f);
            var outward=unit.rotation*Quaternion.Euler(0,180,0);
            lockerPivot=LockerHinge(unit);
            var beam=player.flashlight;
            float power=beam.intensity;
            float Ease(float t)=>Mathf.SmoothStep(0,1,t);
            void Frame(float slide){
                var eye=unit.TransformPoint(.51f,1.523f,-2.15f);
                var target=unit.TransformPoint(.05f,1.095f,-.29f);
                view.SetPositionAndRotation(Vector3.Lerp(initial,eye,slide),Quaternion.Slerp(initialLook,Quaternion.LookRotation(target-eye),slide));
            }
            float walk=Mathf.Max(.21f,Vector3.Distance(origin,front)/1.46f);
            player.Animate("Walk",.08f/enterSpeed);
            player.animationPlayer["Walk"].speed=enterSpeed;
            for(float t=0;t<walk;t+=Time.deltaTime*enterSpeed){
                float f=Ease(t/walk);
                body.SetPositionAndRotation(Vector3.Lerp(origin,front,f),Quaternion.Slerp(rotation,unit.rotation,f));
                Frame(f);
                shelterFill=f;Brightness();
                beam.intensity=power*(1-f);
                yield return null;
            }
            shelterFill=1;Brightness();
            beam.enabled=false;beam.intensity=power;
            body.SetPositionAndRotation(front,unit.rotation);Frame(1);
            if(!witness)witness=LockerWitness(unit);
            player.Animate("Interact",.07f/enterSpeed);
            var interact=player.animationPlayer["Interact"];
            float priorSpeed=interact.speed;
            interact.speed*=enterSpeed;
            doorAudio.OpenLocker(cues,exiting:false);
            void SwingDoor(float u)=>lockerPivot.localRotation=Quaternion.Euler(0,103*Ease(u),0);
            for(float t=0;t<.86f;t+=Time.deltaTime*enterSpeed){
                reach=Ease(t/.28f)*(1-Ease((t-.39f)/.21f));
                SwingDoor((t-.32f)/.54f);yield return null;
            }
            reach=0;SwingDoor(1);
            interact.speed=priorSpeed;
            if(!witness)witness=LockerWitness(unit);
            for(int pass=0;pass<2;pass++){
                bool enter=pass==0;
                if(!enter){player.SetPlayerVisible(true);Frame(1);}
                float speed=enter?enterSpeed:1;
                player.TimedShelter(enter,speed);
                for(float t=0;t<.91f;t+=Time.deltaTime*speed){
                    float u=enter?t/.91f:1-t/.91f;
                    // Leave the capsule exposed until Horora crosses the locker threshold.
                    if(motor.enabled!=(u<.5f))motor.enabled=u<.5f;
                    body.SetPositionAndRotation(Vector3.Lerp(front,insidePoint,Ease(u)),enter?Quaternion.Slerp(unit.rotation,outward,Ease((u-.32f)/.65f)):outward);
                    yield return null;
                }
                if(enter)body.SetPositionAndRotation(insidePoint,outward);
                doorAudio.CloseLocker(cues);
                for(float t=0;t<.43f;t+=Time.deltaTime*speed){
                    SwingDoor(1-t/.43f);
                    if(!enter){shelterFill=1-Ease(t/.43f);Brightness();}
                    yield return null;
                }
                SwingDoor(0);
                if(!enter||player.hp<=0)break;
                yield return null;
                Hidden=true;player.SetPlayerVisible(false);
                foreach(var monster in floors[level].GetComponentsInChildren<WardMonster>())
                    monster.CompleteShelterEntry();
                float pan=0,tilt=8;
                view.SetPositionAndRotation(unit.TransformPoint(0,1.725f,-.433f),outward*Quaternion.Euler(9,0,0));
                if(witness&&witness.isActiveAndEnabled&&!witness.Stunned){
                    yield return InspectLocker(witness,unit);
                    if(LockerHunter){
                        Hidden=false;
                        yield return PullFromLocker(unit,insidePoint,front);
                        break;
                    }
                }
                while(!leaveLocker){
                    if(ReadControls&&!paused&&Mouse.current!=null){
                        var d=Mouse.current.delta.ReadValue()*Sensitivity;
                        pan=Mathf.Clamp(pan+d.x*.09f,-32,32);tilt=Mathf.Clamp(tilt-d.y*.08f,-9,23);
                        view.rotation=outward*Quaternion.Euler(tilt,pan,0);
                    }
                    if(!paused&&ReadControls&&Keyboard.current!=null&&Down(Key.E))break;
                    yield return null;
                }
                Hidden=false;
                foreach(var monster in floors[level].GetComponentsInChildren<WardMonster>())
                    monster.NoticeLockerExit();
                player.SetPlayerVisible(true);Frame(1);doorAudio.OpenLocker(cues,exiting:true);
                for(float t=0;t<.43f;t+=Time.deltaTime){SwingDoor(t/.43f);yield return null;}
                SwingDoor(1);
            }
            lockerPivot=null;shelterFill=0;Brightness();player.Teleport(front);
            body.rotation=outward;player.yaw=outward.eulerAngles.y;
            player.flashlight.enabled=player.lightOn;InSequence=false;
            if(LockerHunter){
                var hunter=LockerHunter;
                LockerHunter=null;
                if(hunter.voice==WardVoice.Matron)yield return MatronBite(hunter);
                else hunter.FinishLockerStrike();
            }
            player.PlaceCamera(1);
        }
        void DrawSlit(){
            GUI.color=new Color(.006f,.009f,.01f,.997f);
            GUI.DrawTexture(Rect.MinMaxRect(uiBounds.xMin,uiBounds.yMin,uiBounds.xMax,267),Texture2D.whiteTexture);
            GUI.DrawTexture(Rect.MinMaxRect(uiBounds.xMin,453,uiBounds.xMax,uiBounds.yMax),Texture2D.whiteTexture);
            GUI.color=Color.white;
            if(!LockerHunter)KeyPrompt(PromptAction.Exit);
        }
    }
    public partial class HororaPlayer {
        public void TimedShelter(bool enter,float speed=1){
            Timed("Stow",.91f/speed,.11f/speed);
            var state=animationPlayer["Stow"];
            if(!enter){state.time=state.length;state.speed=-state.speed;}
        }
    }
}
