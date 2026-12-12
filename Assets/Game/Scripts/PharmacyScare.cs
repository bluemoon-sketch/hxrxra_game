using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string pharmacyKey=checkpoint+".pharmacy";
        public bool PharmacyBroken {get;private set;}
        HospitalDoor pharmacy,emergencyLink,receptionExit;
        WardMonster crawler;
        AudioClip pharmacySlam,pharmacyImpact;

        void PrepareFirstFloor(){
            var floor=floors[0].transform;
            // These are the door centers in Ward1, independent of the order of the leaves.
            HospitalDoor Door(float x,float z)=>doors.Single(d=>d.transform.parent==floor&&
                (d.transform.localPosition-new Vector3(x,.026f,z)).sqrMagnitude<.0025f);
            pharmacy=Door(8,3.3f);
            emergencyLink=Door(-10.2f,17);
            receptionExit=Door(-2.85f,15.75f);
            crawler=floor.GetComponentsInChildren<WardMonster>(true).Single(m=>m.voice==WardVoice.Crawler);
            crawler.gameObject.SetActive(false);
            yelpBubble=Resources.Load<Texture2D>("HororaYelp");
            pharmacySlam=Resources.Load<AudioClip>("Doors/FireCloseA");
            pharmacyImpact=Resources.Load<AudioClip>("Foley/WallHitA");
        }

        void SetPharmacyBroken(bool broken){
            PharmacyBroken=broken;
            pharmacy.Swing(broken?0:1,-1);
            if(broken)JamLeaves(0);
            Physics.SyncTransforms();
        }

        void JamLeaves(float recoil){
            // One hinge has slipped. Keep both solid panels wedged across the opening.
            pharmacy.hinges[0].localRotation=Quaternion.Euler(0,3.7f*recoil-3.4f,-1.3f);
            pharmacy.hinges[1].localRotation=Quaternion.Euler(0,-3.7f*recoil-2,0);
        }

        bool CheckPharmacy(Vector3 position,bool use){
            var local=pharmacy.transform.InverseTransformPoint(position);
            if(Mathf.Abs(local.x)>pharmacy.span*.5f+.05f||local.z>.5f||local.z< -.94f)return false;
            if(!PharmacyBroken){
                if(local.z<-.46f)return false;
                StartCoroutine(PharmacyScare());
                return true;
            }
            canOpen=!player.Busy&&player.view.transform.forward.x>.1f;
            if(canOpen&&use)StartCoroutine(TryHandle(ArrivalDialogue.Scene.BrokenHandle));
            return true;
        }

        float yelpScale,flinch;
        void PoseFlinch(){
            var side=player.transform.right;
            chest.rotation=Quaternion.AngleAxis(-14*flinch,side)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(19*flinch,side)*head.rotation;
            arm.rotation=Quaternion.AngleAxis(-54*flinch,side)*arm.rotation;
            elbow.rotation=Quaternion.AngleAxis(-51*flinch,side)*elbow.rotation;
        }
        // "꺄락!" is hand-lettered on the transparent speech balloon.
        Texture2D yelpBubble;
        void DrawYelp(){
            if(Event.current.type!=EventType.Repaint||!yelpBubble)return;
            var top=player.view.WorldToScreenPoint(head.position+Vector3.up*.287f);
            float width=190*Mathf.Min(Screen.height/720f,Screen.width/1280f)*yelpScale;
            float height=width*yelpBubble.height/yelpBubble.width;
            float x=Mathf.Clamp(top.x-width*.45f,0,Screen.width-width);
            float y=Mathf.Max(5,Screen.height-top.y-height);
            GUI.DrawTexture(new Rect(x,y,width,height),yelpBubble);
        }

        IEnumerator PharmacyScare(){
            InSequence=true;
            hint="";
            var view=player.view;
            var cam=view.transform;
            float wide=view.fieldOfView;
            player.flashlight.enabled=false;
            var stand=new Vector3(7.13f,.013f,3.30f);
            player.Teleport(stand);
            player.yaw=90;player.pitch=6;
            player.transform.rotation=Quaternion.Euler(0,90,0);
            player.ShowEquipment(false);
            player.SetPlayerVisible(false);
            var light=new GameObject("Pharmacy spill").AddComponent<Light>();
            light.range=5.6f;
            light.color=new Color(.69f,.84f,1);
            light.transform.position=new Vector3(7.24f,1.77f,3.78f);
            var monster=crawler.transform;
            var doorCenter=pharmacy.transform.position;
            var start=doorCenter+new Vector3(.89f,-.014f,0);
            // A brief sideways spring from behind the right jamb, entirely inside the pharmacy.
            var hidden=start+new Vector3(1.12f,0,-1.22f);
            monster.SetPositionAndRotation(hidden,Quaternion.LookRotation(start-hidden));
            crawler.BeginScare();
            for(float t=0;t<.27f;t+=Time.deltaTime){
                float u=1-Mathf.Pow(1-t/.27f,2);
                monster.position=Vector3.Lerp(hidden,start,u)+Vector3.up*(.085f*Mathf.Sin(u*Mathf.PI));
                monster.rotation=Quaternion.Slerp(Quaternion.LookRotation(start-hidden),Quaternion.LookRotation(Vector3.left),u);
                cam.position=new Vector3(7.32f,.89f,3.08f);
                cam.LookAt(new Vector3(8.6f,.56f,3.30f));
                view.fieldOfView=Mathf.Lerp(66,53,u);
                light.intensity=Mathf.Lerp(.7f,3.2f,u);
                yield return null;
            }
            monster.rotation=Quaternion.LookRotation(Vector3.left);
            const float reaction=.51f,impact=1.85f;
            bool slam=false,struck=false,flinched=false;
            crawler.RoarAtDoor();
            for(float t=0;t<impact+.62f;t+=Time.deltaTime){
                float close=Mathf.InverseLerp(impact-.25f,impact,t);
                float shock=Mathf.Max(0,t-impact);
                float recoil=Mathf.Exp(-shock*9)*Mathf.Sin(shock*52);
                float retreat=Mathf.SmoothStep(0,1,shock/.31f);
                monster.position=start+Vector3.right*(.52f*retreat-.13f*close);
                crawler.PushLeaves(pharmacy,t,close,impact);
                pharmacy.Swing(1-close,-1);
                if(!slam&&t>=impact-.96f){slam=true;cues.PlayOneShot(pharmacySlam,.92f);}
                if(!struck&&t>=impact){
                    struck=true;
                    cues.PlayOneShot(pharmacyImpact,.86f);
                    SetPharmacyBroken(true);
                    if(ReadControls){PlayerPrefs.SetInt(pharmacyKey,1);PlayerPrefs.Save();}
                }
                if(struck)JamLeaves(recoil);

                if(t<reaction){
                    float rise=Mathf.Sin(Mathf.PI*t/.94f);
                    cam.position=new Vector3(7.32f+.11f*rise,.89f-.18f*rise,3.08f);
                    cam.LookAt(new Vector3(8.6f,.56f+.04f*rise,3.30f));
                    view.fieldOfView=53-6*rise;
                    light.intensity=3.2f;
                }else if(t<1.47f){
                    // Cut on the roar and keep both Horora and the doorway in frame.
                    float u=t-reaction;
                    if(!flinched){flinched=true;player.SetPlayerVisible(true);player.Flinch();}
                    float step=Mathf.SmoothStep(0,1,u/.36f);
                    flinch=Mathf.SmoothStep(0,1,u/.14f)*(1-Mathf.SmoothStep(0,1,(u-.29f)/.52f));
                    player.transform.position=stand+new Vector3(-.76f*step,.12f*Mathf.Sin(step*Mathf.PI),0);
                    yelpScale=Mathf.SmoothStep(0,1,u/.095f)*(1+.18f*Mathf.Sin(Mathf.Clamp01(u/.21f)*Mathf.PI))
                        *(1-Mathf.SmoothStep(0,1,(u-.78f)/.16f));
                    cam.position=new Vector3(4.67f,1.42f,2.12f);
                    cam.LookAt(new Vector3(7.78f,1.09f,3.51f));
                    view.fieldOfView=54;
                    light.intensity=2.9f;
                }else{
                    yelpScale=flinch=0;
                    player.SetPlayerVisible(false);
                    float pull=Mathf.SmoothStep(0,1,(t-1.47f)/.4f);
                    cam.position=Vector3.Lerp(new Vector3(6.86f,.95f,3.30f),new Vector3(5.97f,1.22f,3.3f),pull)
                        +new Vector3(-.11f*recoil,.06f*recoil,0);
                    cam.LookAt(new Vector3(8.6f,.68f+.39f*pull,3.30f));
                    cam.Rotate(0,0,1.4f*recoil);
                    view.fieldOfView=55+10*pull;
                    light.intensity=Mathf.Lerp(2.9f,1.08f,pull)*(1-.42f*Mathf.Abs(recoil));
                }
                yield return null;
            }
            yelpScale=flinch=0;
            JamLeaves(0);
            crawler.EndScare();
            monster.position=start;
            Destroy(light.gameObject);
            view.fieldOfView=wide;
            player.Animate("Idle",.1f);
            player.ShowEquipment(true);
            player.flashlight.enabled=player.lightOn;
            player.PlaceCamera(1);
            InSequence=false;
        }
    }

    public partial class HororaPlayer {
        internal void Flinch()=>Timed("Hit",.6f,.04f);
    }

    public sealed partial class WardMonster {
        // This actor has no patrol, pursuit, hitbox or combat attack, even on the impact frame.
        bool PharmacyActor=>tour&&!showcase&&voice==WardVoice.Crawler&&transform.parent==tour.floors[0].transform;
        HospitalDoor pushedDoor;
        Transform chestJoint,headJoint;
        Transform[] shoulders,elbows,wrists;
        float brace,shove,snarl;

        internal void BeginScare(){
            gameObject.SetActive(true);
            body.enabled=false;
            throat.Stop();
            Play("Run",0,true);
            clips["Run"].speed=1.85f;
            chestJoint=transform.Find("Hip/Chest");
            headJoint=chestJoint.Find("Head");
            shoulders=new[]{chestJoint.Find("ShoulderR"),chestJoint.Find("ShoulderL")};
            elbows=new[]{shoulders[0].Find("ElbowR"),shoulders[1].Find("ElbowL")};
            wrists=new[]{elbows[0].Find("WristR"),elbows[1].Find("WristL")};
        }
        internal void RoarAtDoor(){
            Play("Idle",.045f,true);
            Vocalize(true);
            throat.volume=.94f;
            throat.pitch=.84f;
        }
        internal void PushLeaves(HospitalDoor door,float time,float close,float impact){
            pushedDoor=door;
            snarl=Mathf.SmoothStep(0,1,time/.22f)*(1-Mathf.SmoothStep(0,1,(time-.44f)/.54f));
            brace=Mathf.SmoothStep(0,1,(time-impact+.78f)/.48f)*(1-Mathf.SmoothStep(0,1,(time-impact)/.25f));
            shove=close;
        }
        void LateUpdate(){
            if(!pushedDoor)return;
            chestJoint.localRotation*=Quaternion.Euler(-24*snarl,0,0);
            headJoint.localRotation*=Quaternion.Euler(-23*snarl,6*snarl*Mathf.Sin(Time.time*37),0);
            // Plant each claw on its leaf, then follow the moving panel through the slam.
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                var hinge=pushedDoor.hinges[i];
                float wrap=Mathf.SmoothStep(0,1,shove*2);
                var target=hinge.TransformPoint(sign*(.86f-.38f*shove),.63f,Mathf.Lerp(-.19f,.31f,wrap));
                var arm=shoulders[i];var elbow=elbows[i];var wrist=wrists[i];
                arm.localRotation*=Quaternion.Euler(-17*snarl,0,sign*16*snarl);
                elbow.localRotation*=Quaternion.Euler(26*snarl,0,0);
                if(brace<=0)continue;
                float upper=elbow.localPosition.magnitude,lower=wrist.localPosition.magnitude;
                var delta=target-arm.position;
                float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
                var axis=delta.normalized;
                float along=(d*d+upper*upper-lower*lower)/(2*d);
                var bend=Vector3.ProjectOnPlane(transform.right*sign+Vector3.up*.52f,axis).normalized;
                var joint=arm.position+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
                arm.rotation=Quaternion.Slerp(arm.rotation,Quaternion.FromToRotation(elbow.position-arm.position,joint-arm.position)*arm.rotation,brace);
                elbow.rotation=Quaternion.Slerp(elbow.rotation,Quaternion.FromToRotation(wrist.position-elbow.position,target-elbow.position)*elbow.rotation,brace);
            }
        }
        internal void EndScare(){
            pushedDoor=null;
            clips["Run"].speed=throat.pitch=1;
            gameObject.SetActive(false);
        }
    }
}
