using UnityEngine;

namespace Ponyeo {
    // Stable bit indices in the checkpoint's defeated-monster mask.
    internal enum UpperKind { None=0, Surgeon=1, Internist=2, Spider=3, Oxygen=4, Cast=5, IV=6, Scope=7 }

    public sealed partial class WardMonster {
        [SerializeField] internal UpperKind upperKind;
        internal bool Upper=>upperKind!=UpperKind.None;
        internal bool Doctor=>upperKind is UpperKind.Surgeon or UpperKind.Internist;
        internal bool UpperBoss=>Doctor||upperKind==UpperKind.Spider;
        // Fifths of a hit keep both ratios exact: 52 x 1.2 and 24 x 2.2.
        internal const int BossHitCost=5,SurgeonHealth=WardenEscapeHits*6,SpiderHealth=24*11;
        int UpperHitCost=>upperKind is UpperKind.Surgeon or UpperKind.Spider?BossHitCost:1;
        internal float BossDivisions=>maxHP/(float)UpperHitCost;
        internal int HealthDivisions=>Upper?Mathf.CeilToInt(BossDivisions):PatientKnockdownHits;
        float ChaseSpeed=>upperKind switch {
            UpperKind.Surgeon=>2.24f, UpperKind.Spider=>3.18f,
            UpperKind.Oxygen when ChargingFromBed=>BreakoutSpeed,
            UpperKind.Cast=>2.05f, UpperKind.Scope=>3.25f, UpperKind.IV=>2.78f, _=>RunSpeed
        };

        // Contact windows are fractions of the baked clip. Range includes the player's capsule.
        readonly struct Strike {
            internal readonly string clip;
            internal readonly float start,end,reach,cosine,damage;
            internal Strike(string clip,float start,float end,float reach,float halfAngle,float damage){
                this.clip=clip;this.start=start;this.end=end;this.reach=reach;
                cosine=Mathf.Cos(halfAngle*Mathf.Deg2Rad);
                this.damage=damage;
            }
        }
        static readonly Strike[] surgery={
            new("AttackScalpel",.44f,.56f,1.59f,53,15),
            new("AttackHeavySaw",.46f,.58f,1.83f,34,32),
            new("AttackForceps",.45f,.55f,1.68f,28,17),
            new("AttackHeavyCross",.45f,.62f,1.71f,76,28),
            new("AttackGrab",.41f,.48f,1.49f,30,SlamDamage)
        }, medicine={
            new("AttackStethoscope",.45f,.57f,1.54f,38,17),
            new("AttackNeck",.46f,.56f,1.36f,32,23),
            new("AttackBackhand",.44f,.58f,1.46f,68,15)
        }, arachnid={
            new("AttackScythe",.43f,.56f,1.76f,76,17),
            new("AttackPounce",.57f,.68f,1.62f,52,22),
            new("AttackPin",.5f,.61f,1.54f,38,20)
        }, oxygen={
            new("AttackHose",.435f,.555f,OxygenHose.Reach,20,16),
            new("AttackLatch",.39f,.47f,1.31f,36,8), // damage per second while draining
            new("AttackTwin",.37f,.67f,1.74f,78,18)
        }, plaster={
            new("AttackSweep",.4f,.56f,2f,79,28),
            new("AttackHammer",2.70f/3.6f,2.87f/3.6f,1.76f,38,34)
        }, claws={
            new("AttackClaws",.27f,.36f,1.37f,56,4)
        }, drip={
            new("AttackIV",.42f,.56f,2f,63,16),
            new("AttackRetch",.55f,.69f,WardBile.Range,0,18)
        };
        Strike[] Moves=>upperKind switch {
            UpperKind.Surgeon=>surgery,UpperKind.Internist=>medicine,UpperKind.Spider=>arachnid,
            UpperKind.Oxygen=>oxygen,UpperKind.Cast=>plaster,UpperKind.IV=>drip,UpperKind.Scope=>claws,
            _=>throw new System.InvalidOperationException("Missing 2F moves")
        };
        Strike strike;
        const float RushStart=2f,RushEnd=2.75f;
        const float CastRushSpeed=8;
        float rushSkip,rushRate,nextRetch,backTime;
        Vector3 backDirection;
        bool backing;
        Collider retchBed;
        float retchDistance;
        // Check again at impact, even if the player swung before this frame's AI tick.
        bool BehindBed=>upperKind==UpperKind.IV&&tour&&tour.player&&
            tour.BedBetween(transform.position,tour.player.transform.position);

        bool GuardBed(float dt){
            var target=tour.player.transform.position;
            // Keep the original bed for collision checks throughout the attack.
            var bed=attacking?retchBed:tour.BedBetween(transform.position,target);
            if(retchBed!=bed){
                if(retchBed)Pursuing=false;
                retchBed=bed;
                path.Reset();
            }
            if(!bed)return false;
            if(sweep!=Sweep.None||closedDoors.Count>0)ClearDoors();
            cooldown-=dt;
            if(recover>0)recover-=dt;
            var delta=Flat(target-transform.position);
            if(!attacking){
                if(!tour.Entered||delta.sqrMagnitude>WardBile.Range*WardBile.Range||!tour.SoundPathOpen(transform.position)){
                    Pursuing=false;
                    Turn(bed.transform.forward*Mathf.Sign(Vector3.Dot(bed.transform.forward,delta)),dt);
                    Play("Idle");
                    return true;
                }
                Track(target);
            }
            if(recover<=0)UpperCombat(dt,true,delta);
            return true;
        }

        bool CastCharging=>upperKind==UpperKind.Cast&&attacking&&strike.clip=="AttackHammer"
            &&rushRate>0&&attackTime>=RushStart&&attackTime<RushEnd;
        int moveIndex;
        float leapDistance,collapse;
        Transform hip;
        Vector3 hipRest;
        WardPartitions partitions;
        void ResetUpper(){
            body.enabled=false;
            transform.SetPositionAndRotation(home,homeFacing);
            breakoutDistance=0;
            waypoint=moveIndex=0;
            surgeonChain=null;
            nextCharge=nextCounter=nextHunt=nextBottle=nextOffbeat=nextSpotlight=0;
            chargeRhythm=counterRhythm=huntRhythm=closeRhythm=default;
            rushNextAtRange=false;
            shovePrimed=halfGrabUsed=forceGrab=holdingHorora=false;
            nextRetch=0;
            retchBed=null;
            if(!hip){
                hip=transform.Find("Hip");
                hipRest=hip.localPosition;
                partitions=GetComponent<WardPartitions>();
            }
            if(partitions)partitions.SetFade(0);
            if(upperKind==UpperKind.Surgeon){
                surgeonFall=null;
                if(partitions)partitions.SurgeonEyeGain(0);
            }
            patientHead=hip.Find("Chest/Neck/Head");
            if(nest)ResetSpider();
            if(upperKind==UpperKind.Oxygen)hose=new OxygenHose(transform,patientHead.Find("Hose"));
        }
        // The IV guard still uses the patient gait and flinch cadence, but never gets back up.
        internal bool FatalUpper=>Upper&&(!RegularPatient||upperKind==UpperKind.IV||
            upperKind==UpperKind.Oxygen&&tour&&tour.FreedOxygen(this));
        bool HasPatientFall=>upperKind is UpperKind.Oxygen or UpperKind.IV;
        void UpperHit(int units,int damage,bool flinch){
            units*=UpperHitCost;
            HP=Mathf.Max(0,HP-units);
            if(upperKind==UpperKind.Surgeon&&!halfGrabUsed&&HP<=maxHP/2){
                HP=Mathf.Max(1,HP);
                forceGrab=true;
                return;
            }
            if(HP>0){
                Track(tour.player.transform.position);
                // Super armor preserves attacks, movement and recovery. A ready close counter still reacts.
                if(upperKind==UpperKind.Surgeon){
                    if(!attacking){
                        var delta=Flat(tour.player.transform.position-transform.position);
                        if(delta.magnitude<=CounterReach&&!TryShoveLeap(delta))TrySurgeonCombo(delta);
                    }
                    return;
                }
                if(upperKind==UpperKind.Spider){
                    if(BroodDue)BeginBroodRegroup();
                    else if(nest&&spiderStage==SpiderStage.Ground)SpiderPressure();
                    return;
                }
                if(!flinch)return;
            }
            if(strokes!=null)foreach(var stroke in strokes)stroke.Hide();
            StopPounding();
            if(HP==0){
                ReleaseSurgeonFX();
                if(upperKind==UpperKind.Surgeon)CancelSurgery();
                if(!FatalUpper){KnockDown();return;}
                if(nest){
                    StopSpider();
                    nest.Dissolve();
                    if(tour.mentionedFlyer)tour.fallenSuhyeon=this;
                }
                tour.MarkDefeated(upperKind);
                if(upperKind==UpperKind.Oxygen)tour.DefeatOxygen();
                ClearDoors();
                Pursuing=attacking=false;
                body.enabled=false;
                collapse=0;
                if(upperKind==UpperKind.Surgeon)BeginSurgeonDeath();
                else Play(HasPatientFall?"Fall":"HitHeavy",.04f,true);
                return;
            }
            // The doctors commit to the wind-up.
            if(attacking&&UpperBoss)return;
            attacking=false;
            left=!left;
            Play(damage>=38?"HitHeavy":left?"HitLeft":"HitRight",.035f,true);
            recover=clips[Motion].length*(UpperBoss?.52f:1f);
            cooldown=recover+.18f;
        }
        void CollapseUpper(){
            collapse+=Time.deltaTime;
            if(upperKind==UpperKind.Surgeon){
                CollapseSurgeon();
                return;
            }
            if(upperKind==UpperKind.Spider){
                FoldSpider();
                return;
            }
            if(HasPatientFall){
                BurnAfterFall(clips["Fall"].length);
                return;
            }
            float fall=Mathf.SmoothStep(0,1,(collapse-.12f)/.65f);
            // Pivot the whole skeleton about the feet after the initial flinch.
            var tilt=Quaternion.Euler(-87*fall,0,0);
            hip.localPosition=tilt*hipRest+Vector3.up*(.20f*fall);
            hip.localRotation=tilt;
            if(upperKind==UpperKind.Scope){
                BurnAfterFall(.91f);
                return;
            }
            if(partitions)partitions.SetFade(Mathf.SmoothStep(0,1,(collapse-.91f)/.49f));
            if(collapse>=1.4f)gameObject.SetActive(false);
        }
        // Sample the settled pose once so the ash lifts off the burnt edges.
        void BurnAfterFall(float settledAt){
            const float burnSeconds=5;
            float age=collapse-settledAt;
            if(age<=0)return;
            if(age>=burnSeconds)gameObject.SetActive(false);
            else if(partitions)partitions.Burn(age/burnSeconds);
        }
        void StartUpperStrike(Strike move,float distance){
            breakoutDistance=0;
            surgeonChain=null;
            strike=move;
            if(nest)spiderHitAt=-10;
            attacking=true;contact=landedStrike=false;attackTime=0;
            leapDistance=Mathf.Clamp(distance-.94f,0,2.65f);
            backing=false;
            if(move.clip=="AttackHammer"){
                // Only skip whole pairs of footfalls. The launch and both loop seams share a pose.
                float travel=Mathf.Clamp(distance-1.03f,0,6);
                rushSkip=travel<2.08f?.6f:travel<4.65f?.3f:0;
                rushRate=(RushEnd-RushStart-rushSkip)*CastRushSpeed/travel;
            }
            if(move.clip=="AttackRetch"){
                nextRetch=Time.time+6;
                retchDistance=distance;
            }
            if(upperKind is UpperKind.Oxygen or UpperKind.Cast)BeginPatientFX();
            Play(move.clip,.075f,true);
        }
        void RushWithCast(float previous){
            if(previous>=RushEnd||attackTime<RushStart||rushRate<=0)return;
            // Clip time may advance faster or slower on a partial run. World speed stays at 8 m/s.
            float elapsed=attackTime-Mathf.Max(previous,RushStart);
            float from=Mathf.Max(previous,RushStart+rushSkip);
            float moving=Mathf.Min(elapsed,(RushEnd-from)/rushRate);
            float step=CastRushSpeed*moving;
            var start=transform.position;
            if(step>0)body.Move(transform.forward*step);
            attackTime=from+moving*rushRate+(elapsed-moving);
            // A wall stops translation, but still let the fist rise from ground level.
            if(Vector3.Dot(transform.position-start,transform.forward)<step*.65f){
                rushRate=0;
                attackTime=Mathf.Max(attackTime,2.60f);
            }
            clips[Motion].time=attackTime;
        }
        void BackAway(float dt){
            const float duration=1.08f;
            if(!backing){
                backing=true;
                backTime=0;
            }
            float step=Mathf.Min(duration-backTime,dt);
            var start=transform.position;
            body.Move((backDirection*(3/duration)+Vector3.down*2)*step);
            backTime+=step;
            if(backTime>=duration||Vector3.Dot(transform.position-start,backDirection)<.1f*step){
                attacking=backing=false;
                cooldown=.36f;
                Play("Idle",.25f);
            }else if(dt>0)WalkPatient(-Flat(transform.position-start).magnitude/dt);
        }
        void UpperCombat(float dt,bool visible,Vector3 delta){
            if(attacking){
                if(spotlight){AdvanceSpotlight(dt);return;}
                if(throwingBottle){AdvanceBottle(dt);return;}
                if(surgeonChain!=null){AdvanceSurgeonCombo(dt);return;}
                if(upperKind==UpperKind.IV&&strike.clip=="AttackIV"&&contact&&attackTime>=.72f){
                    BackAway(dt);
                    return;
                }
                float length=clips[strike.clip].length;
                float previous=attackTime;
                float before=previous/length;
                if(nest&&previous<length*strike.start){
                    dt=SpiderWindup(previous,length*strike.start,dt);
                    clips[Motion].time=previous+dt;
                }
                attackTime+=dt;
                if(strike.clip=="AttackRetch"&&previous<length*strike.start+WardBile.Duration&&delta.sqrMagnitude>.001f){
                    // Follow sideways movement with a short lag. A sudden dodge can outrun the turn.
                    var facing=transform.rotation;
                    var aim=Quaternion.Slerp(facing,Quaternion.LookRotation(delta),1-Mathf.Exp(-10*dt));
                    transform.rotation=Quaternion.RotateTowards(facing,aim,90*dt);
                }
                if(strike.clip=="AttackHammer")RushWithCast(previous);
                float phase=attackTime/length;
                bool latch=strike.clip=="AttackLatch";
                if(strike.clip=="AttackPounce"||latch){
                    float Jump(float u)=>Mathf.SmoothStep(0,leapDistance,latch?(u-.2f)/.23f:(u-.25f)/.34f);
                    body.Move(transform.forward*(Jump(phase)-Jump(before)));
                    if(!latch&&nest&&before<.59f&&phase>=.59f)SpiderLanding();
                }
                // Sweeping across the contact window also catches a skipped frame.
                if(upperKind==UpperKind.Scope)AdvanceClaws(before,phase,dt,delta);
                else if(!contact&&before<=strike.end&&phase>=strike.start){
                    if(strike.clip=="AttackRetch"){
                        contact=true;
                        WardBile.Launch(this,patientHead,strike.damage,contactSound,retchBed,retchDistance);
                    }else TryUpperContact();
                }
                if(latch&&phase>=strike.end&&phase<.75f&&!draining){
                    attackTime=.75f*length;
                    clips[Motion].time=attackTime;
                }
                if(phase>=1){
                    attacking=false;
                    cooldown=strike.damage>=20?.92f:.57f;
                    if(upperKind==UpperKind.Surgeon)cooldown*=.8f;
                    if(upperKind==UpperKind.Spider)cooldown*=.84f;
                    if(nest||upperKind==UpperKind.Surgeon)StartReturn(StrikeReturn,landedStrike);
                    Play("Idle");
                }
                return;
            }
            float distance=delta.magnitude;
            if(nest&&(TryVolley(visible,delta,distance)||TrySpiderMelee(visible,delta)))return;
            if(upperKind==UpperKind.Surgeon&&(visible||Pursuing)){
                bool blocked=SurgeonPathBlocked(delta);
                if(TrySpotlight(delta,blocked))return;
                if(blocked){
                    var target=tour.player.transform.position;
                    if(BottleReady&&cooldown<=0&&Clear(target,1.66f)&&tour.SoundPathOpen(transform.position)&&
                       SurgeonBottle.CanLob(transform.position,target)){
                        Turn(delta,dt);
                        if(!TryBottle(delta,true))Play("Idle");
                    }else FollowRoute(dt);
                    return;
                }
                if(!visible){FollowRoute(dt);return;}
                // Keep closing the gap when both ranged options are unavailable.
                bool far=distance>SurgeonFarRange&&Clear(tour.player.transform.position,.73f);
                if(far||SecondPhase&&rushNextAtRange&&distance>=2.28f)Turn(delta,dt);
                if(TryShoveLeap(delta)||TryBottle(delta)||TrySurgeonCombo(delta))return;
                if(far){
                    if(!BottleReady&&!rushNextAtRange)FollowRoute(dt);
                    else Play("Idle");
                    return;
                }
            }
            var next=Moves[moveIndex];
            if(upperKind==UpperKind.IV)next=drip[!retchBed&&distance<=drip[0].reach?0:1];
            if(upperKind==UpperKind.Cast)next=plaster[distance>=2?1:0];
            float range=next.clip switch {
                "AttackClaws"=>3.8f,"AttackPounce" or "AttackLatch"=>3.65f,"AttackHammer"=>7.03f,
                "AttackSweep" or "AttackIV" or "AttackRetch" or "AttackHose"=>next.reach,_=>next.reach-.16f
            };
            if(!visible||distance>range||(!retchBed&&!Clear(tour.player.transform.position,.73f))){
                FollowRoute(dt);
                return;
            }
            Turn(delta,dt);
            // Hold firing distance between volleys. Only close in when out of range or obstructed.
            if(!retchBed&&next.clip=="AttackRetch"&&Time.time<nextRetch){Play("Idle");return;}
            if(cooldown>0||Vector3.Dot(transform.forward,delta.normalized)<(range>2?.998f:.94f)){Play("Idle");return;}
            if(nest)classicNext=false;
            StartUpperStrike(next,distance);
            if(next.clip!="AttackRetch")moveIndex=(moveIndex+1)%Moves.Length;
        }
        void TryUpperContact(){
            var p=tour.player;
            var target=p.transform.position;
            var d=Flat(target-transform.position);
            if(strike.clip=="AttackHose"&&Mathf.Abs(Vector3.Dot(d,transform.right))>.37f)return;
            if(tour.Hidden||tour.BlockMonsters||p.hp<=0||Mathf.Abs(target.y-transform.position.y)>1.05f||
                d.magnitude>strike.reach||Vector3.Dot(transform.forward,d.normalized)<strike.cosine||
                !Clear(target,.73f)||!Clear(target,p.Crouched?.75f:1.06f)||!tour.SoundPathOpen(transform.position))return;
            contact=true;
            if(strike.clip=="AttackGrab"){
                if(p.CanBeDrained&&!tour.InSequence)BeginSurgeonHold(false);
                return;
            }
            if(strike.clip=="AttackLatch"){
                if(p.CanBeDrained)tour.StartCoroutine(tour.OxygenDrain(this,strike.damage,contactSound));
                return;
            }
            if(upperKind==UpperKind.Scope){
                contact=p.UpperImpact(this,contactSound,strike.damage);
            }else if(strike.clip=="AttackIV"){
                contact=p.IVShove(transform.position,contactSound,strike.damage);
                if(contact)backDirection=-d.normalized;
            }else if(p.UpperImpact(this,contactSound,strike.damage)){
                landedStrike=true;
                if(upperKind is UpperKind.Oxygen or UpperKind.Cast)PatientImpactFX(target);
                else if(upperKind==UpperKind.Surgeon)SurgeonHitFX(target);
                else if(nest){
                    spiderHitAt=attackTime;
                    SpiderImpact(1,strike.clip is "AttackPounce" or "AttackPin",false);
                }
            }
        }
    }

    public partial class HororaPlayer {
        internal bool CanBeDrained=>!Dodging&&!ultimate&&Time.time>=staggerUntil;
        internal bool UpperImpact(WardMonster attacker,AudioClip sound,float damage){
            if(Dodging||Time.time<staggerUntil||tour.BlockMonsters||tour.Hidden||hp<=0)return false;
            WardDamage(sound,damage);
            float stun=damage>=20?.55f:.38f;
            if(attacker.UpperBoss&&hp>0)BossPush(attacker,damage>=20?1.75f:1.05f,stun);
            else WardRecoil(attacker.transform.position,stun);
            return true;
        }
        const float ShoveDuration=.48f;
        float shoveTime,shoveDistance,shoveDuration;
        HororaTumble pushRig;
        bool bossShove;
        void PoseBossPush(){
            if(!bossShove||shoveTime<=0||!visual||hp<=0||tour.InSequence||Time.deltaTime<=0)return;
            pushRig??=new HororaTumble(this);
            pushRig.CatchPush(1-shoveTime/shoveDuration,recoil);
        }
        internal void BossPush(WardMonster attacker,float distance,float duration){
            if(Dodging||hp<=0||ultimate||tour.InSequence)return;
            ShoveBack(attacker.transform.position,distance,duration);
            bossShove=true;
            if(recoil.sqrMagnitude<.001f)recoil=attacker.transform.forward;
        }
        internal bool IVShove(Vector3 source,AudioClip sound,float damage){
            if(Dodging||Time.time<staggerUntil||tour.BlockMonsters||tour.Hidden||hp<=0)return false;
            WardDamage(sound,damage);
            ShoveBack(source);
            return true;
        }
        internal void ShoveBack(Vector3 source,float distance=2,float duration=ShoveDuration){
            if(!ultimate&&!tour.InSequence){
                WardRecoil(source,duration);
                shoveDuration=shoveTime=duration;
                shoveDistance=distance;
                movement=movementSmooth=Vector3.zero;
            }
        }
        // Integrate the ease-out and a low airborne arc through the normal collision controller.
        Vector3 ShoveStep(float dt){
            float a=shoveTime/shoveDuration;
            shoveTime=Mathf.Max(0,shoveTime-dt);
            float b=shoveTime/shoveDuration;
            float arc=.86f*Mathf.Min(1,shoveDuration/ShoveDuration);
            return recoil*(shoveDistance*(a*a-b*b))+Vector3.up*(arc*(b*(1-b)-a*(1-a)));
        }
    }
}
