using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public bool PharmacyBroken {get;private set;}
        HospitalDoor pharmacy,dispensaryLink,clinicEntrance,emergencyLink,receptionExit;
        WardMonster crawler;
        AudioClip pharmacySlam,pharmacyImpact,pharmacyKnocks,pharmacyShock,pharmacyRoar,pharmacyShriek;
        AudioSource pharmacySound,distantKnocks;
        AudioLowPassFilter knockFilter;
        float nextPharmacyKnock;
        void UpdatePharmacyKnocks(float dt){
            if(!entranceBoards.activeSelf||!inside||level!=0||PharmacyBroken||pharmacySound||paused){
                if(distantKnocks&&distantKnocks.isPlaying)distantKnocks.Stop();
                return;
            }
            if(!distantKnocks){
                // Keep the filter off the door itself so it never muffles the scare.
                var emitter=new GameObject("Pharmacy knocks");
                emitter.transform.SetParent(pharmacy.transform,false);
                emitter.transform.localPosition=Vector3.up;
                distantKnocks=emitter.AddGameAudio(SoundBus.Ambience);
                knockFilter=emitter.AddComponent<AudioLowPassFilter>();
                knockFilter.lowpassResonanceQ=1f;
                distantKnocks.playOnAwake=false;
                distantKnocks.clip=pharmacyKnocks;
                distantKnocks.spatialBlend=.8f;
                distantKnocks.minDistance=3;
                distantKnocks.maxDistance=20;
                distantKnocks.rolloffMode=AudioRolloffMode.Linear;
                distantKnocks.dopplerLevel=0;
                nextPharmacyKnock=1.25f;
            }
            // Use Horora's distance, independent of the camera orbit behind her.
            var offset=player.transform.position-pharmacy.transform.position;
            offset.y=0;
            float near=Mathf.InverseLerp(10f,2f,offset.magnitude);
            knockFilter.cutoffFrequency=350f*Mathf.Pow(20f,near);
            distantKnocks.volume=Mathf.SmoothStep(.16f,.72f,near)*roomGain*(Hidden?.5625f:1f);
            nextPharmacyKnock-=dt*(1f+near);
            if(nextPharmacyKnock>0||distantKnocks.isPlaying)return;
            distantKnocks.pitch=Random.Range(.63f,.69f)+.26f*near;
            distantKnocks.Play();
            nextPharmacyKnock=Random.Range(4.6f,5.5f);
        }

        void PrepareFirstFloor(){
            var floor=floors[0].transform;
            // These are the door centers in Ward1, independent of the order of the leaves.
            HospitalDoor Door(float x,float z)=>doors.Single(d=>d.transform.parent==floor&&
                (d.transform.localPosition-new Vector3(x,.026f,z)).sqrMagnitude<.0025f);
            pharmacy=Door(8,3.3f);
            dispensaryLink=Door(13.86f,7.5f);
            dispensaryEntrance=Door(10.2f,15);
            PrepareBoards(dispensaryEntrance,DoorId.DispensaryBoards,false);
            clinicEntrance=Door(-8,12.65f);
            emergencyLink=Door(-10.2f,17);
            PrepareSecondStall(floor);
            receptionExit=Door(-2.85f,15.75f);
            treatmentWest=Door(-4.7f,22.1f);
            treatmentSouth=Door(-2.45f,20.02f);
            examWest=Door(8,21.12f);
            examNorth=Door(10.43f,24.45f);
            injectionWest=Door(8,27.75f);
            generatorDoor=Door(-12.9f,34.35f);
            electricalDoor=Door(6.6f,34.35f);
            storageLink=Door(10,39.3f);
            storageLink.heldOpen=false;
            PreparePowerDoor();
            // Start open into the rooms, but allow the player to shut each behind them.
            Door(-8,26.57f).Swing(1,1);
            Door(-4.9f,34.35f).Swing(1,-1);
            storageDoor=Door(13.61f,34.35f);
            storageDoor.heldOpen=false;
            storageDoor.Swing(0,1);
            loungeSouth=Door(2.92f,25.04f);
            loungeNorth=Door(2.6f,30);
            loungeWest=Door(-4.7f,27.55f);
            matron=floor.GetComponentsInChildren<WardMonster>(true).Single(m=>m.voice==WardVoice.Matron&&!m.showcase);
            PrepareEastPassage(floor);
            ClinicalRooms.Furnish(this);
            crawler=floor.GetComponentsInChildren<WardMonster>(true).Single(m=>m.voice==WardVoice.Crawler);
            crawler.gameObject.SetActive(false);
            yelpBubble=Resources.Load<Texture2D>("HororaYelp");
            pharmacySlam=Resources.Load<AudioClip>("Foley/PharmacySlam");
            pharmacyImpact=Resources.Load<AudioClip>("Foley/WallHitA");
            pharmacyKnocks=Resources.Load<AudioClip>("Foley/PharmacyKnocks");
            pharmacyShock=Resources.Load<AudioClip>("Foley/PharmacyShock");
            pharmacyRoar=Resources.Load<AudioClip>("Foley/PharmacyRoar");
            pharmacyShriek=Resources.Load<AudioClip>("Foley/PharmacyShriek");
        }

        void SetPharmacyBroken(bool broken){
            PharmacyBroken=broken;
            pharmacy.Swing(broken?0:1,-1);
            // Open into the clinic, leaving the west corridor clear. The map updates on approach.
            clinicEntrance.Swing(broken?1:0,1);
            if(broken)JamLeaves(0);
            Physics.SyncTransforms();
        }

        void JamLeaves(float recoil){
            // One hinge has slipped. Keep both solid panels wedged across the opening.
            pharmacy.hinges[0].localRotation=Quaternion.Euler(0,3.7f*recoil-3.4f,-1.3f);
            pharmacy.hinges[1].localRotation=Quaternion.Euler(0,-3.7f*recoil-2,0);
        }

        bool CheckPharmacy(Vector3 position){
            if(PharmacyBroken)return false;
            var local=pharmacy.transform.InverseTransformPoint(position);
            if(Mathf.Abs(local.x)>pharmacy.span*.5f+.05f||local.z>.5f||local.z< -1.77f)return false;
            // Catch a deliberate approach two steps early, not someone crossing the lobby.
            if(local.z<-.46f){
                var travel=player.GetComponent<CharacterController>().velocity;
                travel.y=0;
                if(travel.x<.15f||travel.x<Mathf.Abs(travel.z))return false;
            }
            StartCoroutine(PharmacyScare());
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
        Texture2D yelpBubble,ambushBubble;
        void DrawYelp(){
            var bubble=crawlerScene?ambushBubble:lounge!=null?lounge.yelp:sujinYelp?sujinYelp:yelpBubble;
            if(Event.current.type!=EventType.Repaint||!bubble)return;
            bubble=localizedPrint.Read(bubble);
            var top=player.view.WorldToScreenPoint(head.position+Vector3.up*.287f);
            float width=(lounge!=null?286:sujinYelp?222:190)*Mathf.Min(Screen.height/720f,Screen.width/1280f)*yelpScale;
            float height=width*bubble.height/bubble.width;
            float x=Mathf.Clamp(top.x-width*.45f,0,Screen.width-width);
            float y=Mathf.Max(5,Screen.height-top.y-height);
            if(figureZoom>0){
                x=Mathf.Lerp(x,Screen.width*.22f-width*.5f,figureZoom);
                y=Mathf.Lerp(Mathf.Min(y,Screen.height-height),Screen.height*.55f-height*.5f,figureZoom);
            }
            GUI.DrawTexture(new Rect(x,y,width,height),bubble);
        }

        IEnumerator ApproachPharmacy(Vector3 stand){
            var view=player.view;
            var cam=view.transform;
            var body=player.transform;
            var walk=player.animationPlayer["Walk"];
            var start=stand-Vector3.right*(walk.length*1.125f);
            var entry=pharmacy.transform.position;
            player.Teleport(start);
            player.yaw=90;player.pitch=6;
            body.rotation=Quaternion.Euler(0,90,0);
            player.ShowEquipment(false);
            player.flashlight.enabled=player.lightOn;
            pharmacySound=pharmacy.gameObject.AddGameAudio();
            pharmacySound.playOnAwake=false;
            pharmacySound.spatialBlend=.42f;
            pharmacySound.minDistance=4;
            // Two pairs at the doorway, then another pair while Horora walks up.
            pharmacySound.clip=pharmacyKnocks;
            pharmacySound.pitch=.92f;
            pharmacySound.loop=true;
            pharmacySound.Play();
            const float pause=1.4f,steps=1.02f;
            bool moving=false;
            for(float t=0;t<pause+steps;t+=Time.deltaTime){
                pharmacySound.volume=Mathf.SmoothStep(0,1,(pause+steps-t)/.1f);
                if(!moving&&t>=pause){
                    moving=true;
                    player.Animate("Walk",.07f);
                    walk.time=0;
                    walk.speed=walk.length/steps;
                }
                float u=Mathf.Clamp01((t-pause)/steps);
                float push=Mathf.SmoothStep(0,1,t/(pause+steps));
                body.position=Vector3.Lerp(start,stand,u);
                cam.position=start+new Vector3(-1.51f+.33f*push+.7f*u,1.61f-.18f*push,-.69f);
                cam.LookAt(entry+new Vector3(.58f,1.03f-.15f*push,0));
                view.fieldOfView=Mathf.Lerp(54,45,push);
                var lamp=body.position+new Vector3(.21f,1.34f,.16f);
                player.flashlight.transform.SetPositionAndRotation(lamp,
                    Quaternion.LookRotation(entry+new Vector3(1.18f,.78f-.23f*push,0)-lamp));
                yield return null;
            }
            body.position=stand;
            player.Animate("Idle",.07f);
            player.flashlight.enabled=false;
            player.SetPlayerVisible(false);
        }

        IEnumerator PharmacyScare(){
            InSequence=true;
            if(distantKnocks)distantKnocks.Stop();
            var view=player.view;
            var cam=view.transform;
            float wide=view.fieldOfView;
            var stand=new Vector3(7.13f,.013f,3.30f);
            yield return ApproachPharmacy(stand);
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
            // The rush and the shriek reuse this source at their original speed and level.
            pharmacySound.Stop();
            pharmacySound.loop=false;
            pharmacySound.clip=null;
            pharmacySound.pitch=1;
            pharmacySound.volume=1;
            crawler.BeginScare();
            pharmacySound.spatialBlend=0;
            pharmacySound.PlayOneShot(pharmacyShock,.86f);
            var eye=new Vector3(7.87f,.47f,3.26f);
            var face=new Vector3(8.55f,.40f,3.35f);
            for(float t=0;t<.24f;t+=Time.deltaTime){
                float u=1-Mathf.Pow(1-t/.24f,2);
                monster.position=Vector3.Lerp(hidden,start,u)+Vector3.up*(.085f*Mathf.Sin(u*Mathf.PI));
                monster.rotation=Quaternion.Slerp(Quaternion.LookRotation(start-hidden),Quaternion.LookRotation(Vector3.left),u);
                float zoom=Mathf.SmoothStep(0,1,(t-.045f)/.19f);
                cam.position=Vector3.Lerp(new Vector3(7.17f,1.04f,3.08f),eye,zoom);
                cam.LookAt(face+Vector3.up*(.095f*Mathf.Sin(u*Mathf.PI)));
                view.fieldOfView=Mathf.Lerp(63,33,zoom);
                light.intensity=Mathf.Lerp(.7f,3.2f,u);
                yield return null;
            }
            monster.rotation=Quaternion.LookRotation(Vector3.left);
            // The slam recording starts with 250 ms of door movement before contact.
            const float reaction=.51f,impact=1.85f,closeStart=impact-.25f;
            bool slam=false,struck=false,flinched=false;
            crawler.RoarAtDoor();
            pharmacySound.PlayOneShot(pharmacyShriek);
            for(float t=0;t<impact+.62f;t+=Time.deltaTime){
                float close=Mathf.InverseLerp(closeStart,impact,t);
                float shock=Mathf.Max(0,t-impact);
                float recoil=Mathf.Exp(-shock*9)*Mathf.Sin(shock*52);
                float retreat=Mathf.SmoothStep(0,1,shock/.31f);
                monster.position=start+Vector3.right*(.52f*retreat-.13f*close);
                crawler.PushLeaves(pharmacy,t,close,impact);
                pharmacy.Swing(1-close,-1);
                if(!slam&&t>=closeStart){slam=true;cues.PlayOneShot(pharmacySlam,.94f);}
                if(!struck&&t>=impact){
                    struck=true;
                    SetPharmacyBroken(true);
                    if(ReadControls){progress.pharmacy=1;MarkProgressChanged();}
                }
                if(struck)JamLeaves(recoil);

                if(t<reaction){
                    float rise=Mathf.SmoothStep(0,1,(t+.035f)/.24f);
                    float kick=Mathf.Exp(-8*t)*Mathf.Sin(61*t);
                    cam.position=eye+new Vector3(-.055f*rise,.16f*rise+.023f*kick,0);
                    cam.LookAt(face+Vector3.up*(.225f*rise));
                    cam.Rotate(0,0,1.8f*kick);
                    view.fieldOfView=33+4*rise;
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
            Destroy(pharmacySound);pharmacySound=null;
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
            BindUpperBody();
        }
        void BindUpperBody(){
            if(chestJoint)return;
            chestJoint=transform.Find("Hip/Chest");
            if(Upper){
                headJoint=patientHead;
                shoulders=new[]{chestJoint.Find("ArmR"),chestJoint.Find("ArmL")};
                elbows=new[]{shoulders[0].Find("ArmRMid"),shoulders[1].Find("ArmLMid")};
                wrists=new[]{elbows[0].Find("ArmRTip"),elbows[1].Find("ArmLTip")};
                return;
            }
            headJoint=chestJoint.Find("Head");
            shoulders=new[]{chestJoint.Find("ShoulderR"),chestJoint.Find("ShoulderL")};
            elbows=new[]{shoulders[0].Find("ElbowR"),shoulders[1].Find("ElbowL")};
            wrists=new[]{elbows[0].Find("WristR"),elbows[1].Find("WristL")};
        }
        internal void RoarAtDoor(){
            Play("Idle",.045f,true);
        }
        internal void PushLeaves(HospitalDoor door,float time,float close,float impact){
            pushedDoor=door;
            snarl=Mathf.SmoothStep(0,1,time/.22f)*(1-Mathf.SmoothStep(0,1,(time-.44f)/.54f));
            brace=Mathf.SmoothStep(0,1,(time-impact+.78f)/.48f)*(1-Mathf.SmoothStep(0,1,(time-impact)/.25f));
            shove=close;
        }
        void LateUpdate(){
            if(crawlMotion!=null){PoseCrawler();return;}
            if(HP<=0&&FatalUpper){CollapseUpper();return;}
            if(nest)TraceSpider();
            if(upperKind==UpperKind.Surgeon){PlantSurgeonFeet();PoseSawSweep();PoseBottle();DrawSurgeonFX();}
            if(nest||upperKind==UpperKind.Surgeon)PoseBossReturn();
            if(Upper&&RegularPatient)PlantPatientFeet();
            if(upperKind is UpperKind.Oxygen or UpperKind.Cast)DrawPatientFX();
            PoseFacingChange();
            MonsterSteps();
            if(pattern!=Pattern.None){PosePattern();return;}
            if(doorTime>=0){PosePounding();return;}
            if(voice==WardVoice.Matron){
                if(inLoungeScene)PoseLounge();
                else if(Biting)PoseBite();
                else if(lockerReach>0)PoseLockerGrab();
                else if(!showcase)PoseBlindHunt();
                if(!inLoungeScene)UpdateMatronVeil();
                return;
            }
            if(lockerReach>0){PoseLockerGrab();return;}
            if(windowPose){PoseWindowStrike();return;}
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
            windowPose=false;
            clips["Walk"].speed=1;
            clips["Run"].speed=throat.pitch=1;
            gameObject.SetActive(false);
        }
    }
}
