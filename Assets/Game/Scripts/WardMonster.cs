using UnityEngine;

namespace Ponyeo {
    [RequireComponent(typeof(Animation),typeof(CharacterController))]
    public sealed partial class WardMonster : MonoBehaviour, IStrikeTarget {
        public HospitalTour tour;
        public bool showcase;
        public string Motion {get;private set;}
        public bool Pursuing {get;private set;}
        [Min(1)] public int maxHP=180;
        [Min(0)] public float stunSeconds=5;
        public int HP {get;private set;}
        // Keep damageable patients identifiable through wind-ups and temporary guards.
        internal bool HasPatientHealthBar=>isActiveAndEnabled&&!showcase&&HP>0&&!Stunned&&
            (Upper?!UpperBoss:voice==WardVoice.WardPatient);
        Transform patientHead;
        internal Vector3 PatientHealthAnchor=>patientHead?patientHead.position+Vector3.up*.41f:transform.position+Vector3.up*(standingHeight+.18f);
        public bool Stunned=>Motion=="Fall"||Motion=="GetUp"||(Upper&&HP==0);
        const float Reach=1.62f,RunSpeed=2.58f,PursuitSight=11f;
        static readonly string[] Samples={"HitLeft","HitRight","HitHeavy","Attack","Fall"};
        [Tooltip("World-space patrol points. Leave empty to guard the spawn position.")]
        public Vector3[] patrol=System.Array.Empty<Vector3>();
        Vector3 home;
        Quaternion homeFacing;
        float standingHeight;
        bool ducking;
        Animation clips;
        CharacterController body;
        WardPath path;
        Vector3 lastSeen;
        const int PatientKnockdownHits=6;
        internal static float PatientRespawnSeconds(UpperKind kind)=>kind==UpperKind.None?60f:30f;
        bool RegularPatient=>!showcase&&(Upper?upperKind is UpperKind.Oxygen or UpperKind.Cast or UpperKind.IV
            :voice==WardVoice.WardPatient);
        int patientContacts;
        internal const int WardenEscapeHits=52;
        int waypoint,sample,receivedHits;
        bool left,attacking,contact;
        float recover,cooldown,idle,preview,attackTime,downTime;
        void Awake(){
            body=GetComponent<CharacterController>();clips=GetComponent<Animation>();
            if(RegularPatient)stunSeconds=PatientRespawnSeconds(upperKind);
            home=transform.position;homeFacing=transform.rotation;
            if(voice==WardVoice.Matron&&!showcase&&patrol.Length==0)SetLoungePatrol();
            if(voice==WardVoice.Matron)PrepareVeil();
            if(!showcase&&GetComponent<SkinnedMeshRenderer>()&&!GetComponent<WardPartitions>())gameObject.AddComponent<WardPartitions>();
            standingHeight=body.height;
            path=new WardPath(body.radius,voice==WardVoice.Warden?2.26f:body.height);
            clips.cullingType=AnimationCullingType.AlwaysAnimate;
        }
        void OnEnable(){
            returnMove=ReturnMove.None;
            recoveryTake=0;
            if(Upper)ResetUpper();
            PrepareVoice();
            HP=maxHP;
            if(!Upper&&RegularPatient&&!patientHead)patientHead=transform.Find("Hip/Chest/Head");
            matronHits=receivedHits=patientContacts=0;
            lastPattern=lastHeavy=Pattern.None;
            lastChargeWasFeint=false;
            wardenEscaping=false;
            if(voice==WardVoice.Matron)ResetHunt();
            else ClearDoors();
            Biting=false;
            float remaining=0;
            if(RegularPatient&&tour){
                body.enabled=false;
                tour.RestorePatientSpot(upperKind,transform);
                remaining=tour.PatientRemaining(upperKind);
                if(remaining<=0)tour.FinishPatientRecovery(upperKind);
            }
            body.enabled=!PharmacyActor&&remaining<=0;
            transform.Find("Hip").localRotation=Quaternion.identity;
            Pursuing=attacking=contact=false;
            recover=cooldown=idle=0;preview=.7f;sample=0;
            path.Reset();Play("Idle",0,true);
            if(remaining>0){
                // A floor change can disable a patient mid-fall. Resume the same countdown.
                HP=0;
                if(remaining<clips["GetUp"].length&&!PlayerOverlapsPatient()){
                    body.enabled=true;
                    Play("GetUp",0,true);
                    clips[Motion].time=clips[Motion].length-remaining;
                    downTime=remaining;
                }
                else{
                    Play("Fall",0,true);
                    clips[Motion].time=Mathf.Min(clips[Motion].length,PatientRespawnSeconds(upperKind)-remaining);
                }
            }
        }
        void Play(string motion,float fade=.12f,bool restart=false){
            if(ducking&&motion=="Idle")motion="Crouch";
            if(ducking&&motion=="Attack")motion="DuckAttack";
            if(!restart&&motion==Motion)return;
            if(surgeonStride!=null&&surgeonStride.enabled){
                surgeonStride.enabled=false;
                surgeonStride.weight=0;
            }
            if(upperKind==UpperKind.Spider)SpiderMotionVoice(motion);
            else VoiceMotion(motion=="DuckAttack"||Upper&&motion.StartsWith("Attack")?"Attack":motion);
            bool gait=motion is "Walk" or "Run" or "DuckWalk";
            float phase=gait&&Motion is ("Walk" or "Run" or "DuckWalk")?Mathf.Repeat(clips[Motion].normalizedTime,1):0;
            Motion=motion;
            // Waiting for web projectiles or a crossfade can outlast a one-shot
            // by several frames. Keep sampling its final keys under the IK layers.
            if((nest||upperKind==UpperKind.Surgeon)&&clips[motion].clip.wrapMode==WrapMode.Once)
                clips[motion].wrapMode=WrapMode.ClampForever;
            clips[motion].normalizedTime=phase;
            clips.CrossFade(motion,fade);
        }
        internal bool CanReceiveStrike=>isActiveAndEnabled&&!Stunned&&!IgnoresStrike&&!forceGrab&&!holdingHorora&&!(tour&&tour.BlockInput)&&!PharmacyActor&&(!Upper||HP>0);
        public void Hit(int damage,Vector3 point,int hitUnits=1){
            if(damage<=0||hitUnits<=0||!CanReceiveStrike)return;
            if(TryGetComponent<WardPartitions>(out var surface))surface.FlashAt(point,damage>=38);
            if(crawlMotion!=null){HitCrawler(hitUnits);return;}
            // A cutter takes two segments but makes one contact. Invulnerable blows never count.
            bool flinch=!RegularPatient||++patientContacts%3==0;
            if(Upper){UpperHit(hitUnits,damage,flinch);return;}
            bool pushed=false;
            if(flinch&&voice!=WardVoice.Warden)StopPounding();
            if(voice==WardVoice.Matron){
                CancelRush();
                if(tour&&!showcase)AlertMatron(tour.player.transform.position);
                // The flinch already acknowledges a direct hit, so do not add a listening pause.
                listen=0;
                if(++matronHits==3){
                    matronHits=0;
                    StartPush(tour?tour.player.transform.position:point);
                    pushed=true;
                }
            }else if(voice==WardVoice.WardPatient||(voice==WardVoice.Warden&&tour&&!showcase)){
                int limit=voice==WardVoice.Warden?WardenEscapeHits:PatientKnockdownHits;
                receivedHits=Mathf.Min(limit,receivedHits+hitUnits);
                HP=Mathf.CeilToInt(maxHP*(limit-receivedHits)/(float)limit);
                if(voice==WardVoice.Warden){
                    // Only a depleted health bar interrupts the Warden, even during a charge.
                    if(receivedHits>=limit)tour.StartCoroutine(tour.WardenThrow(this,WardenThrowKind.Exit));
                    else if(!Pursuing)Track(tour.player.transform.position);
                    return;
                }
                if(receivedHits>=limit){
                    KnockDown();
                    return;
                }
                if(!flinch){
                    if(tour)Track(tour.player.transform.position);
                    return;
                }
            }else{
                HP=Mathf.Max(0,HP-damage);
                if(HP==0){KnockDown();return;}
            }
            bool heavy=pushed||damage>=38;
            if(!heavy)left=!left;
            string clip=heavy?"HitHeavy":left?"HitLeft":"HitRight";
            attacking=false;
            recover=clips[clip].length;
            if(pushTime>0)recover=Mathf.Max(recover,pushTime);
            cooldown=recover+.24f;
            Play(clip,.034f,true);
            if(tour&&voice!=WardVoice.Matron)Track(tour.player.transform.position);
        }
        void KnockDown(){
            // Knockdown breaks the patient's pursuit and cancels any queued door search.
            if(RegularPatient||voice==WardVoice.WardPatient)Pursuing=false;
            if(!Pursuing)ClearDoors();
            HP=0;
            attacking=contact=false;
            recover=idle=0;
            path.Reset();
            body.enabled=false;
            Play("Fall",.06f,true);
            if(RegularPatient&&tour)tour.StartPatientRecovery(upperKind,transform);
            else downTime=clips["Fall"].length+(showcase?1.6f:stunSeconds);
        }
        bool PlayerOverlapsPatient()=>tour&&tour.player&&Flat(tour.player.transform.position-transform.position).magnitude<body.radius+.3f;
        void Recover(float dt){
            if(RegularPatient&&tour&&Motion=="Fall"){
                // Count the get-up animation toward the recovery time from the last hit.
                if(tour.PatientRemaining(upperKind)>clips["GetUp"].length)return;
            }else if((downTime-=dt)>0)return;
            if(Motion=="Fall"){
                if(PlayerOverlapsPatient())return;
                body.enabled=true;
                Play("GetUp",0,true);
                downTime=clips["GetUp"].length;
                return;
            }
            receivedHits=patientContacts=0;
            if(RegularPatient&&tour)tour.FinishPatientRecovery(upperKind);
            HP=maxHP;cooldown=.7f;preview=.8f;
            Play("Idle",.08f);
        }
        void Track(Vector3 p){
            if(!Pursuing&&sweep==Sweep.None){
                if(nest)nest.AlertSound(transform.position);
                patrolOrigin=transform.position;
                wayBack.Clear();
            }
            sweep=Sweep.None;
            lastSeen=p;Pursuing=true;idle=0;
        }
        static Vector3 Flat(Vector3 p)=>new(p.x,0,p.z);
        void DoorClearance(){
            if(voice!=WardVoice.Warden||!tour)return;
            bool lower=false;
            foreach(var door in tour.doors){
                if((!door.Open&&tour.PlayerDoor!=door)||!door.gameObject.activeInHierarchy)continue;
                var p=door.transform.InverseTransformPoint(transform.position);
                if(Mathf.Abs(p.x)<door.span*.5f+.42f&&Mathf.Abs(p.z)<(ducking?2.28f:2.12f)){
                    lower=true;break;
                }
            }
            if(ducking==lower)return;
            ducking=lower;
            body.height=lower?2.26f:standingHeight;
            body.center=Vector3.up*(body.height*.5f);
        }
        bool Clear(Vector3 target,float height){
            return !Physics.Linecast(transform.position+Vector3.up*height,target+Vector3.up*height,1,QueryTriggerInteraction.Ignore);
        }
        bool InSight(Vector3 target,float height,bool requireFacing){
            var delta=Flat(target-transform.position);
            return tour.Entered&&target.z>.35f&&delta.magnitude<(Pursuing?PursuitSight:7.6f)
                &&(Vector3.Dot(transform.forward,delta.normalized)>.26f||!requireFacing&&(Pursuing||delta.magnitude<2.1f))
                &&Clear(target,height)&&(!Upper||tour.SoundPathOpen(transform.position));
        }
        void Update(){
            if(crawlMotion!=null){TickCrawler();return;}
            if(inLoungeScene)return;
            if(HP<=0&&FatalUpper)return;
            float dt=Time.deltaTime;
            if(PharmacyActor){
                if(dt<=0&&!voicePaused){throat.Pause();voicePaused=true;}
                if(dt>0&&voicePaused){throat.UnPause();voicePaused=false;}
                return;
            }
            VoiceFrame(dt);
            if(dt<=0||wardenEscaping||holdingHorora)return;
            if(upperKind==UpperKind.Surgeon&&OutsideTheatre()){
                PatrolTheatre(dt);
                return;
            }
            if(forceGrab&&!tour.BlockMonsters&&!tour.Hidden&&tour.player.hp>0){
                BeginSurgeonHold(true);
                return;
            }

            if(Stunned){Recover(dt);return;}
            if(nest&&UpdateSpider(dt))return;
            if(showcase){
                preview-=dt;
                if(preview<=0){
                    string next=Samples[sample++%Samples.Length];
                    if(next=="Fall"){KnockDown();return;}
                    Play(next,.04f,true);preview=next=="Attack"?2.05f:1.17f;
                }
                return;
            }
            DoorClearance();
            if(upperKind==UpperKind.Surgeon&&(tour.MonsterSequence||tour.Hidden)&&attacking){
                CancelSurgery();
                attacking=false;
                Play("Idle",.1f);
            }
            if(tour&&tour.BeyondFirstFloor&&!Biting&&!draining){
                if(Pursuing||SearchingForPlayer||closedDoors.Count>0){
                    if(pattern!=Pattern.None)StopPattern();
                    StopPounding();
                    closedDoors.Clear();
                    pushTime=recover=0;
                    BeginSweep(Sweep.Return);
                }
                // Keep walking the return route without reacquiring through the open gate.
                if(tour.BlockMonsters){Play("Idle");return;}
                if(sweep!=Sweep.None)SweepRoom(dt);
                else if(!Resting)FollowRoute(dt);
                else Play("Idle");
                return;
            }
            // Knockback locks Horora's controls, but the Warden is already catching his breath.
            if(pattern==Pattern.Exhausted){
                attackTime+=dt;
                if(attackTime+.00001f<Exhaustion)return;
                StopPattern();
                if(lastPattern is (Pattern.Circle or Pattern.Lane or Pattern.Feint)&&TryCloseAttack())return;
            }
            if(pattern!=Pattern.None){
                if(tour.MonsterSequence||tour.Hidden)StopPattern();
                else{
                    if(!tour.BlockMonsters)AdvancePattern(dt);
                    return;
                }
            }
            if(Biting||draining||tour&&tour.LockerHunter==this)return;
            bool matron=voice==WardVoice.Matron;
            if(upperKind==UpperKind.IV&&tour&&!tour.BlockMonsters&&!tour.Hidden&&GuardBed(dt))return;
            // Finish the current volley against the moving door before switching to pursuit.
            if(tour&&closedDoors.Count>0&&!(attacking&&upperKind==UpperKind.IV&&strike.clip=="AttackRetch")){
                if(tour.PlayerDoor==closedDoors[0].door)StopPounding();
                else if(!tour.BlockMonsters||tour.Sheltering){
                    if(FollowClosedDoors(dt))return;
                }else StopPounding();
            }
            if(tour&&sweep!=Sweep.None&&(!tour.BlockMonsters||tour.Sheltering)&&SweepRoom(dt))return;
            if(tour&&tour.Hidden&&!tour.LockerHunter){
                if(Pursuing&&!Resting&&HuntsByRoom){
                    // A witness is handled by InspectLocker. Otherwise search the last
                    // known position instead of waiting in front of the hidden player.
                    BeginSweep(Sweep.Trail,missedEntry:true);
                }else if(Pursuing){
                    var locker=tour.player.transform.position;
                    var toward=Flat(locker-transform.position);
                    if(!Resting&&toward.sqrMagnitude>2.1f*2.1f)MoveToward(locker,dt);
                    else{Turn(toward,dt);Play("Idle");}
                }else if(voice==WardVoice.WardPatient||(matron&&!Resting))FollowRoute(dt);
                else Play("Idle");
                return;
            }
            if(tour&&(tour.MonsterSequence||tour.Hidden)){
                if(matron){CancelRush();pushTime=0;}
                if(tour.InSequence&&tour.FramingBreakout(this))return;
                attacking=false;recover=0;path.Reset();Play("Idle");return;
            }
            if(tour&&tour.BlockMonsters)return;
            cooldown-=dt;
            if(pushTime>0)PushBack(dt);
            if(matron&&tour&&tour.Entered)UpdateAlert(dt);
            if(recover>0){
                recover-=dt;
                if(recover<=0)Play("Idle",.08f);
                else return;
            }
            if(!tour)return;
            if(matron){
                if(!HuntByEar(dt))FollowRoute(dt);
                return;
            }
            var p=tour.player;
            Vector3 target=p.transform.position;
            var delta=Flat(target-transform.position);
            float distance=delta.magnitude;
            float facing=Vector3.Dot(transform.forward,delta.normalized);
            bool visible=InSight(target,p.Crouched?.72f:1.02f,false);
            bool inReach=visible&&distance<=Reach&&Clear(target,.73f);
            // Sight starts a pursuit and gates contact. Losing sight never ends a pursuit.
            if(visible||Pursuing)Track(target);
            if(voice==WardVoice.Warden){
                if(!TryPattern(visible,delta,distance,dt))FollowRoute(dt);
                return;
            }
            if(Upper){UpperCombat(dt,visible,delta);return;}
            if(attacking){
                attackTime+=dt;
                if(!contact&&attackTime>=StrikeTime){
                    contact=true;
                    if(inReach&&facing>.59f)
                        p.WardImpact(transform.position,contactSound);
                }
                if(attackTime>=clips["Attack"].length){
                    attacking=false;cooldown=.61f;Play("Idle");
                }
                return;
            }
            if(inReach&&distance<=1.28f){
                Turn(delta,dt);
                if(cooldown<=0&&facing>.89f){
                    attacking=true;contact=false;attackTime=0;Play("Attack",.085f,true);
                }else Play("Idle");
                return;
            }
            FollowRoute(dt);
        }
        void FollowRoute(float dt){
            if(idle>0){idle-=dt;Play("Idle");return;}
            Vector3 goal=Pursuing?lastSeen:patrol.Length==0?home:patrol[waypoint];
            // Line up the wide shoulders with the narrow double doors before turning.
            float arrival=!Pursuing&&voice==WardVoice.Warden?.035f:.19f;
            if(Flat(goal-transform.position).magnitude<arrival){
                if(!Pursuing){
                    if(patrol.Length==0)transform.rotation=Quaternion.RotateTowards(transform.rotation,homeFacing,148*dt);
                    else{waypoint=(waypoint+1)%patrol.Length;idle=voice==WardVoice.Matron?1.1f:.38f;}
                }
                Play("Idle");return;
            }
            MoveToward(goal,dt,Pursuing);
        }
        float StrikeTime=>clips["Attack"].length*.505f;
        void MoveToward(Vector3 goal,float dt,bool seekDoors=false){
            int queued=closedDoors.Count;
            bool closing=Pursuing&&tour&&tour.level==0&&(voice is WardVoice.Matron or WardVoice.WardPatient)
                &&Flat(goal-tour.player.transform.position).sqrMagnitude<.01f;
            var next=path.Next(transform.position,goal,tour,seekDoors?closedDoors:null,closing);
            if(closedDoors.Count>queued){
                CancelRush();
                return;
            }
            Vector3 step=Flat(next-transform.position);
            Turn(step,dt);
            bool running=Pursuing||sweep is Sweep.Approach or Sweep.Trail;
            float baseSpeed=ducking?.9f:running?ChaseSpeed:.92f;
            float speed=voice==WardVoice.Matron&&tour?
                (running?MatronRunSpeed:tour.player.walkSpeed*.7f):baseSpeed;
            if(ReturningToPatrol){
                speed*=ReturnSpeedMultiplier;
                // Match the run stride to the faster return without speeding up the search.
                if(!ducking){running=true;baseSpeed=RunSpeed;}
            }
            float pace=upperKind==UpperKind.Spider?SpiderPace:1f;
            speed*=pace;
            float alignment=Mathf.Clamp01(Vector3.Dot(transform.forward,step.normalized));
            var start=transform.position;
            var motion=Vector3.ClampMagnitude(step,speed*alignment*dt)+Vector3.down*(2*dt);
            if(upperKind==UpperKind.Surgeon)MoveInTheatre(motion);
            else body.Move(motion);
            float rate=Flat(transform.position-start).magnitude/(speed*dt);
            if(rate<.12f)Play("Idle");
            else if(upperKind==UpperKind.Surgeon)MoveSurgeonFeet(speed*rate);
            else if(Upper&&RegularPatient)WalkPatient(speed*rate);
            else{
                string gait=ducking?"DuckWalk":running&&!Upper?"Run":"Walk";
                Play(gait);
                clips[Motion].speed=(Upper?Mathf.Clamp(speed/.96f,.8f,1.85f*pace):speed/baseSpeed)*Mathf.Clamp(rate,.33f,1.1f);
            }
        }
        void Turn(Vector3 dir,float dt){
            if(dir.sqrMagnitude<=.0001f)return;
            float rate=Pursuing||sweep==Sweep.Approach||ReturningToPatrol?395:148;
            if(Pursuing&&upperKind==UpperKind.Spider)rate=475;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),rate*dt);
        }
    }
}
