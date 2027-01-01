using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float LightLock=2f,Touchdown=2.68f,DirectRadius=1.28f,WaveRadius=3.65f,WaveTime=.59f;
        float nextSpotlight;
        bool spotlight,airborne,wavePassed;
        Vector3 lightTarget,leapTile;
        Light theatreSpot;
        SurgeonMark lightMark;

        bool TrySpotlight(Vector3 d,bool blocked){
            if(cooldown>0||Time.time<nextSpotlight||tour.player.hp<=0||d.magnitude>=PursuitSight||
               d.magnitude<(blocked?2.1f:3.6f)||!tour.SoundPathOpen(transform.position))return false;
            // A committed bottle follow-up gets the open lane. Vault low furniture when blocked.
            if(!blocked&&(rushNextAtRange||d.magnitude>BottleMinRange&&BottleReady))return false;
            var target=transform.position+d;
            if(!FindLanding(target,out leapTile))return false;
            StartSpotlight(target,0);
            return true;
        }
        void StartSpotlight(Vector3 target,float lead){
            spotlight=attacking=true;
            wavePassed=airborne=contact=false;
            attackTime=lead;
            strikeOrigin=transform.position;
            lightTarget=target;
            nextSpotlight=Time.time+18;
            lightMark=new SurgeonMark(transform);
            var lamp=new GameObject("Tracking surgical lamp");
            lamp.transform.SetParent(transform,false);
            theatreSpot=lamp.AddComponent<Light>();
            theatreSpot.type=LightType.Spot;
            theatreSpot.range=4.1f;
            theatreSpot.innerSpotAngle=39;
            theatreSpot.spotAngle=52;
            lamp.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
            Play("Idle",.1f,true);
            TheatreSound("NeuroClick",.81f);
            AdvanceSpotlight(0);
        }
        void TheatreSound(string name,float gain){
            SurgeonFoley(tour.cues,name,gain);
        }
        static bool SurgeonFoley(AudioSource source,string name,float gain){
            var clip=Resources.Load<AudioClip>("Foley/"+name);
            if(!clip||!source)return false;
            source.PlayOneShot(clip,gain);
            return true;
        }

        // Compress before launch, tuck the trailing leg and absorb the weight on landing.
        void PoseLeap(){
            if(attackTime<1.57f||attackTime>Touchdown+.46f)return;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float coil=Ease(1.57f,1.91f)*(1-Ease(1.91f,LightLock+.06f));
            float tuck=Ease(LightLock,LightLock+.25f)*(1-Ease(Touchdown-.28f,Touchdown));
            float sink=Ease(Touchdown-.04f,Touchdown+.09f)*(1-Ease(Touchdown+.09f,Touchdown+.46f));
            float down=.17f*coil+.14f*sink;
            hip.localPosition-=Vector3.up*down;
            BindUpperBody();
            float flight=Mathf.InverseLerp(LightLock,Touchdown,attackTime);
            float twist=19*coil+26*tuck*(1-2*flight)-15*sink;
            chestJoint.localRotation*=Quaternion.Euler(21*coil-13*tuck+9*sink,twist,7*tuck-6*sink);
            patientHead.localRotation*=Quaternion.Euler(-12*coil+8*tuck,-twist*.71f,4*sink);
            shoulders[0].localRotation*=Quaternion.Euler(-31*tuck+16*sink,0,22*tuck);
            shoulders[1].localRotation*=Quaternion.Euler(23*tuck-18*sink,0,-14*tuck);
            void Fold(string name,float side,float height,float reach){
                var top=hip.Find(name);
                var knee=top.Find(name+"Mid");
                var foot=knee.Find(name+"Tip");
                var goal=transform.InverseTransformPoint(foot.position)+new Vector3(0,down+height*tuck,reach*tuck);
                var leg=new HororaTumble.Limb(top,knee,foot);
                leg.Reach(transform,goal,new Vector3(side*.39f,0,1),Mathf.Clamp01(2*(coil+tuck+sink)),true);
            }
            Fold("LegR0",1,.32f,.21f);
            Fold("LegL0",-1,.22f,-.32f);
        }

        bool ClearLanding(Vector3 p){
            float radius=body.radius+.03f;
            return !Physics.CheckCapsule(p+Vector3.up*(radius+.04f),p+Vector3.up*(body.height-radius),
                radius,1,QueryTriggerInteraction.Ignore);
        }
        bool FindLanding(Vector3 target,out Vector3 tile){
            tile=transform.position;
            var toward=Flat(transform.position-target).normalized;
            if(toward.sqrMagnitude<.1f)toward=-transform.forward;
            // Offset by the saw's reach. Never drop the controller onto the victim or into equipment.
            for(int i=0;i<8;i++){
                int angle=(i%2==0?1:-1)*((i+1)/2)*45;
                var candidate=TheatrePoint(target+Quaternion.Euler(0,angle,0)*toward*.94f,body.radius+.05f);
                if((target-candidate).sqrMagnitude<.77f*.77f||!ClearLanding(candidate))continue;
                var step=candidate-transform.position;
                if(Physics.SphereCast(transform.position+Vector3.up*1.84f,.32f,step.normalized,out _,
                        step.magnitude,1,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(candidate+Vector3.up*.86f,target+Vector3.up*.86f,1,QueryTriggerInteraction.Ignore))continue;
                tile=candidate;
                return true;
            }
            return false;
        }

        void CancelSpotlight(){
            if(!spotlight)return;
            if(airborne){
                transform.position=strikeOrigin;
                body.enabled=true;
            }
            spotlight=airborne=false;
            lightMark.Release();
            lightMark=null;
            Destroy(theatreSpot.gameObject);
        }

        void AdvanceSpotlight(float dt){
            float before=attackTime;
            attackTime+=dt;
            var player=tour.player;
            var d=Flat(player.transform.position-strikeOrigin);
            if(before<LightLock){
                lightTarget=strikeOrigin+d;
                if(d.sqrMagnitude>.01f)Turn(d,dt);
                if(before<1.39f&&attackTime>=1.39f)Play("AttackHeavySaw",.13f,true);
                if(attackTime>=LightLock){
                    if(!FindLanding(lightTarget,out leapTile)){
                        CancelSpotlight();
                        attacking=false;
                        cooldown=.39f;
                        nextSpotlight=Time.time+3;
                        Play("Idle");
                        return;
                    }
                    airborne=true;
                    body.enabled=false;
                    TheatreSound("HeavyAirA",.8f);
                }
            }

            float age=attackTime-Touchdown;
            if(airborne){
                float u=Mathf.InverseLerp(LightLock,Touchdown,attackTime);
                transform.position=Vector3.Lerp(strikeOrigin,leapTile,u)+Vector3.up*(4.68f*u*(1-u));
                transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(lightTarget-leapTile),Mathf.Clamp01(dt*13));
                if(age>=0){
                    // The player may have stepped onto the landing tile after the lock.
                    var away=Flat(leapTile-player.transform.position);
                    if(away.sqrMagnitude<.77f*.77f){
                        var dir=away.sqrMagnitude<.001f?(leapTile-lightTarget).normalized:away.normalized;
                        var free=TheatrePoint(leapTile+dir*(.8f-away.magnitude),body.radius+.05f);
                        if(ClearLanding(free)&&Flat(free-player.transform.position).magnitude>=.77f)transform.position=free;
                        else if(FindLanding(strikeOrigin+d,out var alternate))transform.position=alternate;
                    }
                    airborne=false;
                    body.enabled=true;
                    SurgeonSlamFX(lightTarget);
                    if(!SurgeonFoley(tour.cues,"SurgeonLand",.82f))TheatreSound("SurgeonBodyFall",.75f);
                }
            }

            if(Motion=="AttackHeavySaw"){
                float pose=attackTime<LightLock?Mathf.Lerp(.02f,.30f,(attackTime-1.39f)/.61f):
                    age<0?Mathf.Lerp(.30f,.36f,(attackTime-LightLock)/.45f)+.13f*Mathf.InverseLerp(-.23f,0,age):Mathf.Lerp(.49f,.98f,age/1.06f);
                clips[Motion].normalizedTime=pose;
            }
            theatreSpot.transform.position=lightTarget+Vector3.up*2.88f;
            theatreSpot.color=attackTime<LightLock?new Color(.73f,.91f,1):new Color(1,.06f,.024f);
            theatreSpot.intensity=(attackTime<LightLock?5:9)*Mathf.Clamp01(1-age/.36f);
            if(age<0){
                lightMark.Draw(lightTarget,DirectRadius,attackTime/LightLock,SurgeonMark.Track);
                return;
            }

            float front=Mathf.Lerp(DirectRadius,WaveRadius,age/WaveTime);
            lightMark.Draw(lightTarget,front,age/WaveTime,SurgeonMark.Shock);
            // One crossing per leap, including a successful dodge. A long frame can cross both zones.
            float range=Flat(player.transform.position-lightTarget).magnitude;
            if(!wavePassed&&range<=front){
                wavePassed=true;
                bool direct=range<=DirectRadius;
                if(!Physics.Linecast(lightTarget+Vector3.up*.54f,player.transform.position+Vector3.up*.72f,1,QueryTriggerInteraction.Ignore)
                   &&player.ComboImpact(this,null,direct?25:10,direct?.5f:.32f)){
                    SurgeonHitFX(player.transform.position);
                }
            }
            if(age>=WaveTime)wavePassed=true;
            if(age<1.08f)return;
            CancelSpotlight();
            attacking=false;
            cooldown=.42f;
            Play("Idle",.12f);
        }
    }

    // Project onto the actual world tile. The mark stays put as its owner spins or jumps.
    sealed class SurgeonMark {
        internal const int Lob=0,Spill=1,Track=2,Shock=3;
        readonly Material material;
        readonly PatientParticles floor;
        internal SurgeonMark(Transform parent){
            material=new Material(Resources.Load<Shader>("SurgeonMark"));
            floor=new PatientParticles(parent,material,2);
        }
        internal void Draw(Vector3 at,float radius,float progress,int mode,float opacity=1){
            material.SetVector("_Tile",at+Vector3.up*.048f);
            material.SetVector("_Pulse",new Vector4(radius,progress,mode,opacity));
            floor.Draw(mode==Track?2:1,at);
        }
        internal void Release(){
            floor.Release();
            Object.Destroy(material);
        }
    }
}
