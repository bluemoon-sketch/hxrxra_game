using UnityEngine;
using System.Collections;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string watcherKey=checkpoint+".watcher";
        internal bool watcherAwake;
        bool watcherStrike;

        internal void PlaceWatcher(GameObject model,Transform parent){
            var actor=Instantiate(model,parent,false);
            actor.name="Recovery - Internist";
            actor.layer=10;
            actor.transform.SetLocalPositionAndRotation(new Vector3(1.47f,.015f,20.4f),Quaternion.Euler(0,-12,0));
            actor.AddComponent<WardPartitions>();
            var south=System.Array.Find(doors,d=>d.transform.parent==floors[1].transform&&
                (d.transform.localPosition-new Vector3(0,.026f,18.5f)).sqrMagnitude<.0025f);
            actor.AddComponent<WatcherDoctor>().Bind(this,south,scopeTwo,scopeHall);
        }

        internal void WatcherCaught(WatcherDoctor watcher){
            StartCoroutine(WatcherAttack(watcher));
        }
        IEnumerator WatcherAttack(WatcherDoctor watcher){
            watcherStrike=InSequence=true;
            player.PrepareForBite();
            player.SetPlayerVisible(false);
            var cam=player.view;
            var beam=player.flashlight;
            float lens=cam.fieldOfView,clip=cam.nearClipPlane;
            var color=beam.color;
            float light=beam.intensity;
            var anchor=watcher.transform.position;
            var delta=anchor-player.transform.position;
            delta.y=0;
            var toward=Quaternion.LookRotation(delta);
            player.transform.rotation=toward;
            player.yaw=toward.eulerAngles.y;
            player.pitch=4;
            watcher.transform.rotation=Quaternion.LookRotation(-delta);
            // Keep the portrait clear of partitions and swinging door leaves.
            watcher.transform.position=anchor+Vector3.up*60;
            cam.nearClipPlane=.018f;
            beam.enabled=true;
            bool struck=false,returned=false;
            try{
                for(float t=0;t<1.46f;t+=Time.deltaTime){
                    if(!struck&&t>=.33f){
                        struck=true;
                        player.WardDamage(null,25);
                        bloodAt=Time.time;
                        player.Struggle();
                    }
                    if(t<1.02f){
                        var face=watcher.Lunge(t);
                        float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                        float impact=Mathf.Max(0,t-.33f);
                        float kick=t<.33f?0:Mathf.Exp(-impact*12);
                        float reach=.93f+.39f*E(0,.105f)-.29f*E(.11f,.29f)+.52f*E(.29f,.35f)-.82f*E(.52f,1.02f);
                        cam.fieldOfView=54+9*kick;
                        float distance=face.Height/(2*reach*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
                        var roll=Quaternion.AngleAxis(-6+10*E(.12f,.33f)+kick*13*Mathf.Cos(impact*52),Vector3.forward);
                        var aim=Quaternion.LookRotation(-face.Forward,face.Up)*roll;
                        var eye=face.Center+face.Forward*distance+aim*new Vector3(.012f*Mathf.Sin(9*t),-.003f+kick*.028f*Mathf.Cos(87*impact),0);
                        cam.transform.SetPositionAndRotation(eye,aim);
                        beam.transform.SetPositionAndRotation(eye+aim*new Vector3(-.035f,-.05f,-.09f),aim);
                        beam.intensity=(distance+.09f)*(distance+.09f)*(2.8f+kick*3.8f);
                        beam.color=Color.Lerp(new Color(.83f,.97f,1),new Color(1,.21f,.11f),kick);
                    }else{
                        if(!returned){
                            returned=true;
                            watcher.transform.position=anchor;
                            watcher.ReleaseFace();
                            player.SetPlayerVisible(true);
                        }
                        float back=Mathf.Clamp01((t-1.02f)/.44f);
                        cam.nearClipPlane=clip;
                        cam.fieldOfView=lens+11*(1-back)*(1-back);
                        beam.color=color;
                        beam.intensity=light*(.3f+.7f*back);
                        beam.enabled=player.lightOn;
                        player.PlaceCamera(Time.deltaTime);
                    }
                    yield return null;
                }
            }finally{
                watcher.transform.position=anchor;
                watcher.ReleaseFace();
                cam.fieldOfView=lens;
                cam.nearClipPlane=clip;
                beam.color=color;
                beam.intensity=light;
                beam.enabled=player.lightOn;
                player.SetPlayerVisible(true);
                player.ShowEquipment(true);
                player.PlaceCamera(1);
                watcherStrike=InSequence=false;
            }
        }
    }

    // Resolve gaze after the player camera has moved.
    [DefaultExecutionOrder(600)]
    internal sealed class WatcherDoctor : MonoBehaviour, IStrikeTarget {
        HospitalTour tour;
        HospitalDoor[] gates;
        HospitalDoor waitingDoor;
        float openAt;
        WardPath path;
        Animation clips;
        Transform head,chest,leftHand,rightHand,hip,neck,rightThigh,leftThigh;
        WatcherFace face;
        AudioSource steps,sting;
        readonly AudioClip[] shoes=new AudioClip[3];
        float stride,unseen,cooldown;
        int shoe;
        bool attacking;
        internal void Bind(HospitalTour owner,params HospitalDoor[] route){
            tour=owner;
            gates=route;
            body=gameObject.AddComponent<CapsuleCollider>();
            body.radius=Radius;
            body.height=1.98f;
            body.center=Vector3.up*1.02f;
            playerBody=owner.player.GetComponent<CharacterController>();
            path=new WardPath(Radius,2.04f,p=>Zone(p)!=Outside);
            clips=GetComponent<Animation>();
            hip=transform.Find("Hip");
            rightThigh=hip.Find("LegR0");
            leftThigh=hip.Find("LegL0");
            head=transform.Find("Hip/Chest/Neck/Head");
            chest=transform.Find("Hip/Chest");
            neck=chest.Find("Neck");
            leftHand=chest.Find("ArmL/ArmLMid/ArmLTip");
            rightHand=chest.Find("ArmR/ArmRMid/ArmRTip");
            clips.playAutomatically=false;
            clips.Stop();
            clips.cullingType=AnimationCullingType.AlwaysAnimate;
            steps=gameObject.AddGameAudio();
            steps.spatialBlend=1;
            steps.rolloffMode=AudioRolloffMode.Linear;
            steps.minDistance=1.6f;
            steps.maxDistance=15;
            steps.dopplerLevel=0;
            for(int i=0;i<3;i++)shoes[i]=Resources.Load<AudioClip>("Foley/WatcherStep"+(char)('A'+i));
            sting=gameObject.AddGameAudio();
            sting.playOnAwake=false;
            sting.volume=.50f;
            sting.clip=Resources.Load<AudioClip>("Foley/WatcherAttack");
        }
        void OnEnable(){
            if(!clips)return;
            path.Reset();
            flinch=unseen=0;
            waitingDoor=null;
            walking=false;
            Stance();
        }
        void OnDestroy()=>face?.Dispose();
        void Pose(string clip,float phase){
            var state=clips[clip];
            // Sample once. Automatic legacy playback would overwrite the held bones.
            state.enabled=true;
            state.weight=1;
            state.speed=0;
            state.normalizedTime=phase;
            clips.Sample();
            state.enabled=false;
        }

        // The three thresholds connect consecutive zones. Exclude the other
        // examination rooms, stairs, and the corridors behind the barricades.
        const int Outside=-1;
        internal static int Zone(Vector3 p){
            float x=p.x,z=p.z;
            if(x>=-5&&x<=5&&z>=18.5f&&z<24.5f)return 1;
            if(x>=0&&x<=5&&z>=24.5f&&z<31.8f)return 2;
            if((x>=5&&x<=8.5f&&z>=25.1f&&z<31.8f)||
               (x>=4.5f&&x<=16&&z>=31.8f&&z<35.5f))return 3;
            if((x>=-8.5f&&x< -5&&z>=16.5f&&z<25.45f)||
               (x>=-8&&x<=1.95f&&z>=15&&z<18.5f))return 0;
            return Outside;
        }

        bool Visible(Camera cam){
            bool Seen(Vector3 p){
                Vector3 v=cam.WorldToViewportPoint(p);
                return v.z>cam.nearClipPlane&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&
                    !Physics.Linecast(cam.transform.position,p,1,QueryTriggerInteraction.Ignore);
            }
            var root=transform.position;
            // The shoulder camera can see behind Horora's back. Her own gaze cannot.
            var forward=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
            if(Vector3.Dot(root-tour.player.transform.position,forward)<-.12f)return false;
            return Seen(head.position)||Seen(neck.position)||Seen(chest.position)||
                Seen((neck.position+head.position)*.5f)||
                Seen(leftHand.parent.parent.position)||Seen(rightHand.parent.parent.position)||
                Seen(leftHand.parent.position)||Seen(rightHand.parent.position)||
                Seen(leftHand.position)||Seen(rightHand.position)||
                Seen(root+Vector3.up*.89f)||Seen(root+Vector3.up*.36f)||
                Seen(leftThigh.GetChild(0).position)||Seen(rightThigh.GetChild(0).position)||
                Seen(leftThigh.GetChild(0).GetChild(0).position)||Seen(rightThigh.GetChild(0).GetChild(0).position);
        }

        bool FreezeIfSeen(Camera cam){
            if(!Visible(cam))return false;
            bool wasWalking=walking;
            Hold();
            // At a door edge, changing stance can hide the only exposed limb.
            // Freeze the exact pose that was seen so the pose can't restart pursuit.
            if(wasWalking&&!Visible(cam))SampleWalk(walkWeight);
            return true;
        }

        void StopWalking(){
            if(!walking)return;
            walking=false;
            stance=(stance+1)%4;
            Stance();
        }

        void Hold(){
            StopWalking();
            waitingDoor=null;
            unseen=0;
            path.Reset();
            if(steps.isPlaying)steps.Stop();
        }

        // The internist is solid and can be displaced, but has no health pool.
        const float Radius=.32f, DoorDelay=.5f, Ramp=1f, PushTime=.11f, Recover=.24f;
        const float PushDistance=.042f, CycleLength=1.52f;
        Vector3 recoil;
        float flinch,walkWeight;
        int stance;
        bool walking;
        CharacterController playerBody;

        static float PursuitSpeed(float elapsed,float runningSpeed)=>
            1.2f*runningSpeed*Mathf.Clamp01(elapsed/Ramp);

        // Time only the uninterrupted wait at this closed door, not its swing.
        bool ReadyToOpen(HospitalDoor door,float now){
            if(door.Open||door.OpeningByMonster||door.Sealed||!door.isActiveAndEnabled||
                (door!=gates[1]&&!tour.CanMonsterOpen(door))){
                waitingDoor=null;
                return false;
            }
            if(waitingDoor!=door){
                waitingDoor=door;
                openAt=now+DoorDelay;
            }
            if(now<openAt)return false;
            waitingDoor=null;
            return true;
        }

        // Plant both shoes for the usual full-body stop.
        void Stance(){
            Pose("Walk",.08f);
            hip.localPosition=new Vector3(0,1.016f,0);
            hip.localRotation=Quaternion.identity;
            Plant(rightThigh,new Vector3(.125f,.114f,.284f));
            Plant(leftThigh,new Vector3(-.104f,.12f,-.11f));
            (float tilt,float turn,float lift,float bend)=stance switch{
                1=>(-15f,10f,6f,8f),
                2=>(9f,-12f,-5f,9f),
                3=>(-3f,5f,12f,-23f),
                _=>(2f,2f,0f,0f)
            };
            neck.localRotation*=Quaternion.Euler(tilt*.3f,turn,tilt);
            head.localRotation*=Quaternion.Euler(-tilt*.55f,-turn*.6f,tilt*.42f);
            rightHand.parent.parent.localRotation*=Quaternion.Euler(-lift,0,lift*.44f);
            rightHand.parent.localRotation*=Quaternion.Euler(bend,turn*.45f,0);
            rightHand.localRotation*=Quaternion.Euler(-bend*.4f,0,-tilt);
            leftHand.localRotation*=Quaternion.Euler(tilt,0,turn);
        }

        // The scan was rigged mid-stride. Its right shin points forward in bind
        // space, so derive the actual bone axes and bend both knees toward +Z.
        void Plant(Transform thigh,Vector3 ankle){
            var knee=thigh.GetChild(0);
            var foot=knee.GetChild(0);
            var delta=ankle-transform.InverseTransformPoint(thigh.position);
            float d=delta.magnitude;
            float upper=knee.localPosition.sqrMagnitude,lower=foot.localPosition.sqrMagnitude;
            float along=(upper-lower+d*d)/(2*d);
            var pole=Vector3.ProjectOnPlane(Vector3.forward,delta).normalized;
            var bend=delta*(along/d)+pole*Mathf.Sqrt(Mathf.Max(0,upper-along*along));
            thigh.rotation=transform.rotation*Quaternion.FromToRotation(knee.localPosition,bend);
            knee.rotation=transform.rotation*Quaternion.FromToRotation(foot.localPosition,delta-bend);
            foot.rotation=transform.rotation;
        }

        void Walk(float moving){
            walking=true;
            walkWeight=moving;
            SampleWalk(moving);
        }

        void SampleWalk(float moving){
            Pose("Walk",Mathf.Repeat(stride+.08f,1));
            float beat=stride*Mathf.PI*2;
            hip.localPosition=new Vector3(.017f*Mathf.Sin(beat),.97f-.034f*Mathf.Cos(2*beat),0);
            // Linear support phase cancels root travel. Lift only the returning shoe.
            void Step(Transform thigh,float phase,float x,float height){
                float t=phase*2;
                float lift=t<1?0:Mathf.Sin((t-1)*Mathf.PI);
                float progress=t<1?1-t:Mathf.SmoothStep(0,1,t-1);
                Plant(thigh,new Vector3(x,height+.105f*lift*lift,(progress-.5f)*CycleLength*.5f));
            }
            Step(rightThigh,stride,.116f,.114f);
            Step(leftThigh,Mathf.Repeat(stride+.5f,1),-.102f,.12f);
            float follow=Mathf.Sqrt(moving);
            float lag=Mathf.Sin(beat-.8f)*moving;
            float sway=Mathf.Sin(beat-.52f)*follow;
            float dip=(Mathf.Cos(2*beat-.76f)-.35f)*follow;
            float catchUp=Mathf.Sin(beat-1.25f)*follow;
            neck.localRotation*=Quaternion.Euler(-5*sway,7.5f*sway,-4.8f*dip+3.4f*sway);
            head.localRotation*=Quaternion.Euler(3.5f*dip,-5*catchUp,-4*catchUp+3*dip);
            leftHand.localRotation*=Quaternion.Euler(0,0,3*lag);
            rightHand.parent.localRotation*=Quaternion.Euler(-4*lag,0,0);
            rightHand.localRotation*=Quaternion.Euler(9*lag,0,-5*lag);
        }

        CapsuleCollider body;
        readonly Collider[] contacts=new Collider[12];

        // Check the whole step even when WardPath returns a cached waypoint.
        // CapsuleCast alone misses obstacles already touching the start capsule.
        float Clearance(Vector3 origin,Vector3 dir,float max){
            const float margin=.015f;
            var half=Vector3.up*(body.height*.5f-body.radius);
            var bottom=origin+body.center-half;
            var top=origin+body.center+half;
            if(Physics.CapsuleCast(bottom,top,Radius,dir,out var hit,max+margin,1,QueryTriggerInteraction.Ignore))
                max=Mathf.Clamp(hit.distance-margin,0,max);
            var offset=dir*max;
            if(max<=0||Zone(origin+offset)==Outside)return 0;
            int count=Physics.OverlapCapsuleNonAlloc(bottom,top,Radius,contacts,1,QueryTriggerInteraction.Ignore);
            if(count==0)
                return Physics.CheckCapsule(bottom+offset,top+offset,Radius,1,QueryTriggerInteraction.Ignore)?0:max;
            if(count==contacts.Length)return 0;
            for(int i=0;i<count;i++){
                // A swinging door may start inside the body. Only allow separation.
                var other=contacts[i];
                if(!Physics.ComputePenetration(body,origin,transform.rotation,other,other.transform.position,
                    other.transform.rotation,out var outward,out _)||Vector3.Dot(dir,outward)<=0)return 0;
            }
            return max;
        }

        // WardPath sweeps with 15 mm of padding. If an opening leaf ends inside
        // that padding, the sweep can miss it while the real body cannot pass.
        // Step out of the padding, then replan from the clear side of the leaf.
        Vector3 ChaseStep(Vector3 here,Vector3 dir,float requested){
            float allowed=Clearance(here,dir,requested);
            if(allowed<requested)path.Reset();
            if(allowed>.00001f)return dir*allowed;

            var half=Vector3.up*(body.height*.5f-body.radius);
            var center=here+body.center;
            int count=Physics.OverlapCapsuleNonAlloc(center-half,center+half,Radius+.016f,
                contacts,1,QueryTriggerInteraction.Ignore);
            Vector3 correction=Vector3.zero;
            for(int i=0;i<count;i++){
                var obstacle=contacts[i];
                var outward=center-obstacle.ClosestPoint(center);
                outward.y=0;
                float distance=outward.magnitude;
                if(distance>.0001f&&distance<Radius+.016f&&Vector3.Dot(outward,dir)<0)
                    correction+=outward*((Radius+.02f-distance)/distance);
            }
            if(correction.sqrMagnitude<.000001f)return Vector3.zero;
            var away=correction.normalized;
            return away*Clearance(here,away,Mathf.Min(requested,correction.magnitude));
        }

        public void Hit(int damage,Vector3 point,int hitUnits=1){
            if(!tour||attacking||tour.InSequence||!isActiveAndEnabled)return;
            var here=transform.position;
            var away=Vector3.ProjectOnPlane(here-tour.player.transform.position,Vector3.up).normalized;
            if(away.sqrMagnitude<.01f)away=-transform.forward;
            Hold();
            // A blocked hit still plays the flinch, without a lateral detour.
            recoil=away*Clearance(here,away,PushDistance);
            flinch=Recover;
            cooldown=Mathf.Max(cooldown,Recover+.5f);
        }

        void RecoilStep(float dt){
            float t=Recover-flinch;
            float Ease(float time)=>1-Mathf.Pow(1-Mathf.Clamp01(time/PushTime),3);
            float step=(Ease(t+dt)-Ease(t))*recoil.magnitude;
            if(step>0){
                var dir=recoil.normalized;
                transform.position+=dir*Clearance(transform.position,dir,step);
            }
            flinch=Mathf.Max(0,flinch-dt);
            Stance();
            float amount=Mathf.Sin(Mathf.PI*Mathf.Sqrt(1-flinch/Recover));
            chest.localRotation*=Quaternion.Euler(-13*amount,4*amount,6*amount);
            neck.localRotation*=Quaternion.Euler(-7*amount,-5*amount,12*amount);
            rightHand.localRotation*=Quaternion.Euler(-14*amount,0,11*amount);
        }

        void LateUpdate(){
            if(attacking||!tour)return;
            var p=tour.player;
            var pos=p.transform.position;
            if(tour.level==1&&!tour.InSequence&&Time.deltaTime>0&&flinch>0){
                cooldown=Mathf.Max(0,cooldown-Time.deltaTime);
                RecoilStep(Time.deltaTime);
                return;
            }
            int to=Zone(pos);
            if(tour.level!=1||!tour.Entered||tour.BlockInput||tour.Hidden||Time.deltaTime<=0||p.hp<=0||to==Outside){
                Hold();return;
            }
            if(to==1)tour.watcherAwake=true;
            if(!tour.watcherAwake)return;
            face??=new WatcherFace(transform);
            cooldown=Mathf.Max(0,cooldown-Time.deltaTime);
            if(FreezeIfSeen(p.view))return;
            float previousSpeed=PursuitSpeed(unseen,p.runSpeed);
            unseen+=Time.deltaTime;
            var here=transform.position;
            pos.y=here.y;
            float distance=Vector3.Distance(here,pos);
            if(cooldown<=0&&distance<1.17f&&distance>.001f&&!p.Dodging&&
               !Physics.Linecast(here+Vector3.up*1.32f,pos+Vector3.up*1.18f,1,QueryTriggerInteraction.Ignore)){
                Hold();
                attacking=true;
                sting.Play();
                tour.WatcherCaught(this);
                return;
            }
            float separation=Radius+playerBody.radius+playerBody.skinWidth+.065f;
            int from=Zone(here);
            if(distance<=separation||from==Outside){waitingDoor=null;return;}
            // Route to the nearest closed door on this chain. Never unlock a
            // player's reader, or use an unlocked room as a shortcut.
            for(int i=from;i!=to;){
                int step=i<to?1:-1;
                var door=gates[Mathf.Min(i,i+step)];
                i+=step;
                if(door.Open)continue;
                var frame=door.transform;
                float side=Mathf.Sign(frame.InverseTransformPoint(here).z);
                pos=frame.position+frame.forward*(side*.71f);
                pos.y=here.y;
                if((here-pos).sqrMagnitude<.62f*.62f){
                    StopWalking();
                    if(ReadyToOpen(door,Time.time))tour.PushDoor(door,side,steps,.58f);
                    path.Reset();
                    return;
                }
                break;
            }
            waitingDoor=null;
            var next=path.Next(here,pos);
            next.y=here.y;
            var delta=next-here;
            if(delta.sqrMagnitude<.0001f)return;
            float speed=PursuitSpeed(unseen,p.runSpeed);
            float travel=(speed+previousSpeed)*.5f*Time.deltaTime;
            var dir=delta.normalized;
            float requested=Mathf.Min(Mathf.Min(travel,distance-separation),delta.magnitude);
            var offset=ChaseStep(here,dir,requested);
            var dest=here+offset;
            if(dest==here)return;
            transform.SetPositionAndRotation(dest,Quaternion.LookRotation(delta));
            if(dest==next)path.Reset();
            float before=stride;
            stride=Mathf.Repeat(stride+offset.magnitude/CycleLength,1);
            Walk(Mathf.Clamp01(speed/(p.runSpeed*1.2f)));
            if((before<.5f)!=(stride<.5f)||before==0){
                shoe=(shoe+1+Random.Range(0,2))%3;
                steps.pitch=Random.Range(.94f,1.05f);
                if(shoes[shoe])steps.PlayOneShot(shoes[shoe],.52f);
            }
        }
        internal WatcherFace Lunge(float t){
            Pose("AttackNeck",Mathf.Lerp(.24f,.72f,Mathf.Clamp01(t/.97f)));
            face.Sample(t);
            return face;
        }
        internal void ReleaseFace(){
            if(!attacking)return;
            face?.Sample(-1);
            Stance();
            cooldown=3.4f;
            attacking=false;
        }
    }
}

