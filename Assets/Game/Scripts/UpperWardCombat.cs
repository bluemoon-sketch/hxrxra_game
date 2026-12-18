using UnityEngine;

namespace Ponyeo {
    // Stable bit indices in the checkpoint's defeated-monster mask.
    internal enum UpperKind { None=0, Surgeon=1, Internist=2, Spider=3, Oxygen=4, Cast=5, IV=6 }

    public sealed partial class WardMonster {
        [SerializeField] internal UpperKind upperKind;
        internal bool Upper=>upperKind!=UpperKind.None;
        internal bool Doctor=>upperKind is UpperKind.Surgeon or UpperKind.Internist;
        internal int HealthDivisions=>Upper?maxHP:PatientKnockdownHits;
        float ChaseSpeed=>upperKind switch {
            UpperKind.Surgeon=>2.24f, UpperKind.Spider=>3.18f,
            UpperKind.Cast=>2.05f, UpperKind.IV=>2.78f, _=>RunSpeed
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
            new("AttackGrab",.41f,.48f,1.49f,30,26)
        }, medicine={
            new("AttackStethoscope",.45f,.57f,1.54f,38,17),
            new("AttackNeck",.46f,.56f,1.36f,32,23),
            new("AttackBackhand",.44f,.58f,1.46f,68,15)
        }, arachnid={
            new("AttackScythe",.43f,.56f,1.76f,76,17),
            new("AttackPounce",.57f,.68f,1.62f,52,22),
            new("AttackPin",.5f,.61f,1.54f,38,20)
        }, oxygen={
            new("AttackHose",.435f,.555f,2.18f,20,16),
            new("AttackLatch",.39f,.47f,1.31f,36,21),
            new("AttackTwin",.37f,.67f,1.74f,78,18)
        }, plaster={
            new("AttackSweep",.4f,.56f,2f,79,28),
            new("AttackHammer",.826f,.87f,1.76f,38,34)
        }, drip={
            new("AttackIV",.45f,.57f,1.66f,32,16),
            new("AttackClaw",.44f,.56f,1.38f,54,12)
        };
        Strike[] Moves=>upperKind switch {
            UpperKind.Surgeon=>surgery,UpperKind.Internist=>medicine,UpperKind.Spider=>arachnid,
            UpperKind.Oxygen=>oxygen,UpperKind.Cast=>plaster,UpperKind.IV=>drip,
            _=>throw new System.InvalidOperationException("Missing 2F moves")
        };
        Strike strike;
        static readonly Strike retch=new("AttackRetch",.55f,.69f,6.8f,0,18);
        const float RushStart=2f,RushEnd=2.75f;
        float rushRemaining,nextRetch;
        bool CastCharging=>upperKind==UpperKind.Cast&&attacking&&strike.clip=="AttackHammer"
            &&attackTime>=RushStart&&attackTime<RushEnd;
        int moveIndex;
        float leapDistance,collapse;
        Transform hip;
        Vector3 hipRest;
        WardPartitions partitions;
        void ResetUpper(){
            body.enabled=false;
            transform.SetPositionAndRotation(home,homeFacing);
            waypoint=moveIndex=0;
            nextRetch=0;
            if(!hip){
                hip=transform.Find("Hip");
                hipRest=hip.localPosition;
                partitions=GetComponent<WardPartitions>();
            }
            if(partitions)partitions.SetFade(0);
            patientHead=hip.Find("Chest/Neck/Head");
        }
        void UpperHit(int units,int damage){
            HP=Mathf.Max(0,HP-units);
            StopPounding();
            if(!Doctor){
                HealthVisibleUntil=Time.time+3;
                tour.ShowPatientHealth(this);
            }
            if(HP==0){
                tour.MarkDefeated(upperKind);
                ClearDoors();
                Pursuing=attacking=false;
                body.enabled=false;
                collapse=0;
                Play("HitHeavy",.04f,true);
                return;
            }
            Track(tour.player.transform.position);
            // The doctors and spider commit to the wind-up. Ordinary patients can be interrupted.
            if(attacking&&(Doctor||upperKind==UpperKind.Spider))return;
            attacking=false;
            left=!left;
            Play(damage>=38?"HitHeavy":left?"HitLeft":"HitRight",.035f,true);
            recover=clips[Motion].length*(Doctor?.52f:1f);
            cooldown=recover+.18f;
        }
        void CollapseUpper(){
            collapse+=Time.deltaTime;
            float fall=Mathf.SmoothStep(0,1,(collapse-.12f)/.65f);
            // Pivot the whole skeleton about the feet after the initial flinch.
            var tilt=Quaternion.Euler(-87*fall,0,0);
            hip.localPosition=tilt*hipRest+Vector3.up*(.20f*fall);
            hip.localRotation=tilt;
            if(partitions)partitions.SetFade(Mathf.SmoothStep(0,1,(collapse-.91f)/.49f));
            if(collapse>=1.4f)gameObject.SetActive(false);
        }
        void StartUpperStrike(Strike move,float distance){
            strike=move;
            attacking=true;contact=false;attackTime=0;
            leapDistance=Mathf.Clamp(distance-.94f,0,2.65f);
            if(move.clip=="AttackHammer")rushRemaining=Mathf.Clamp(distance-1.03f,0,6);
            if(move.clip=="AttackRetch")nextRetch=Time.time+6;
            if(upperKind is UpperKind.Oxygen or UpperKind.Cast)BeginPatientFX();
            Play(move.clip,.075f,true);
        }
        void RushWithCast(float previous){
            float elapsed=Mathf.Min(attackTime,RushEnd)-Mathf.Max(previous,RushStart);
            if(elapsed<=0)return;
            float step=Mathf.Min(rushRemaining,8*elapsed);
            var start=transform.position;
            body.Move(transform.forward*step);
            rushRemaining-=step;
            // Contact ends the rush. The impact still waits for the arm to come down.
            if(attackTime<RushEnd&&(rushRemaining<=.001f||
                Vector3.Dot(transform.position-start,transform.forward)<step*.65f)){
                attackTime=RushEnd;
                clips[Motion].time=attackTime;
            }
        }
        void UpperCombat(float dt,bool visible,Vector3 delta){
            if(attacking){
                float length=clips[strike.clip].length;
                float before=attackTime/length;
                attackTime+=dt;
                if(strike.clip=="AttackHammer")RushWithCast(before*length);
                float phase=attackTime/length;
                bool latch=strike.clip=="AttackLatch";
                if(strike.clip=="AttackPounce"||latch){
                    float Jump(float u)=>Mathf.SmoothStep(0,leapDistance,latch?(u-.2f)/.23f:(u-.25f)/.34f);
                    body.Move(transform.forward*(Jump(phase)-Jump(before)));
                }
                // Sweeping across the window also catches a skipped frame. Never home in after wind-up.
                if(!contact&&before<=strike.end&&phase>=strike.start){
                    if(strike.clip=="AttackRetch"){
                        contact=true;
                        WardBile.Launch(this,patientHead,strike.damage,contactSound);
                    }else TryUpperContact();
                }
                if(latch&&phase>=strike.end&&phase<.75f&&!tour.player.HeldBy(this)){
                    attackTime=.75f*length;
                    clips[Motion].time=attackTime;
                }
                if(phase>=1){
                    attacking=false;
                    cooldown=strike.damage>=20?.92f:.57f;
                    Play("Idle");
                }
                return;
            }
            float distance=delta.magnitude;
            var next=Moves[moveIndex];
            if(upperKind==UpperKind.IV&&distance>=2.35f&&Time.time>=nextRetch)next=retch;
            if(upperKind==UpperKind.Cast)next=plaster[distance>=2?1:0];
            float range=next.clip switch {
                "AttackPounce" or "AttackLatch"=>3.65f,"AttackHammer"=>7.03f,
                "AttackSweep" or "AttackRetch"=>next.reach,_=>next.reach-.16f
            };
            if(!visible||distance>range||!Clear(tour.player.transform.position,.73f)){
                FollowRoute(dt);
                return;
            }
            Turn(delta,dt);
            if(cooldown>0||Vector3.Dot(transform.forward,delta.normalized)<(range>2?.998f:.94f)){Play("Idle");return;}
            StartUpperStrike(next,distance);
            if(next.clip!="AttackRetch")moveIndex=(moveIndex+1)%Moves.Length;
        }
        void TryUpperContact(){
            var p=tour.player;
            var target=p.transform.position;
            var d=Flat(target-transform.position);
            if(strike.clip=="AttackHose"&&Mathf.Abs(Vector3.Dot(d,transform.right))>.37f)return;
            if(tour.Hidden||tour.BlockInput||p.hp<=0||Mathf.Abs(target.y-transform.position.y)>1.05f||
                d.magnitude>strike.reach||Vector3.Dot(transform.forward,d.normalized)<strike.cosine||
                !Clear(target,.73f)||!Clear(target,p.Crouched?.75f:1.06f)||!tour.SoundPathOpen(transform.position))return;
            contact=true;
            if(p.UpperImpact(this,contactSound,strike.damage,strike.clip is "AttackGrab" or "AttackLatch")
                &&upperKind is UpperKind.Oxygen or UpperKind.Cast)PatientImpactFX(target);
        }
    }

    public partial class HororaPlayer {
        WardMonster captor;
        Vector3 grabStart;
        float grabbedAt;
        internal bool HeldBy(WardMonster attacker)=>captor==attacker;
        internal bool UpperImpact(WardMonster attacker,AudioClip sound,float damage,bool grab){
            if(Time.time<staggerUntil||tour.BlockInput||tour.Hidden||hp<=0)return false;
            WardDamage(sound,damage);
            grab=grab&&hp>0&&!ultimate&&!Jumping;
            WardRecoil(attacker.transform.position,grab?1.1f:damage>=20?.55f:.38f);
            if(!grab)return true;
            captor=attacker;
            grabbedAt=Time.time;
            grabStart=transform.position;
            return true;
        }
        bool HeldByMonster(){
            if(!captor)return false;
            float t=Time.time-grabbedAt;
            bool latch=captor.Motion=="AttackLatch";
            if(!captor.isActiveAndEnabled||captor.HP<=0||(!latch&&captor.Motion!="AttackGrab")||t>=(latch?.88f:.99f)){
                captor=null;
                return false;
            }
            if(latch){
                var shoulder=captor.transform.position+captor.transform.forward*.91f;
                shoulder.y=grabStart.y;
                motor.Move(Vector3.Lerp(grabStart,shoulder,Mathf.SmoothStep(0,1,t/.17f))-transform.position);
                gravity=0;
                return true;
            }
            float lift=Mathf.SmoothStep(0,1,t/.55f)*(1-Mathf.SmoothStep(0,1,(t-.72f)/.27f));
            var grip=captor.transform.position+captor.transform.forward*.82f+Vector3.up*.48f;
            // Move through the controller so a wall or equipment can stop the pull.
            motor.Move(Vector3.Lerp(grabStart,grip,lift)-transform.position);
            gravity=0;
            return true;
        }
    }
}
