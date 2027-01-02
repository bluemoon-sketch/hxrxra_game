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

        // Drive the legs, torso and saw from the same impact clock on both leap variants.
        void PoseLeap(){
            if(attackTime<1.4f||attackTime>=Touchdown+.89f)return;
            BindUpperBody();
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float weight=E(1.4f,1.76f)*(1-E(Touchdown+.36f,Touchdown+.89f));
            float load=E(1.41f,1.86f)*(1-E(1.86f,2.035f));
            float kick=E(1.86f,2.06f)*(1-E(2.06f,2.34f));
            float rise=E(1.91f,2.34f);
            float tuck=E(2.01f,2.30f)*(1-E(2.41f,Touchdown));
            float drive=E(2.36f,Touchdown+.025f);
            float strike=E(2.47f,Touchdown+.012f);
            float sink=E(Touchdown-.05f,Touchdown+.085f)*(1-E(Touchdown+.085f,Touchdown+.42f));
            float rebound=E(Touchdown+.085f,Touchdown+.38f);
            float twist=22*load+35*rise-65*drive+21*rebound;
            float lean=29*load-15*kick-8*rise+54*drive+12*sink-18*rebound;
            float bank=9*load+13*rise-29*drive+10*rebound;
            var facing=transform.rotation;
            var shift=new Vector3(.072f*load-.074f*tuck+.058f*drive,
                -.28f*load-.12f*tuck-.11f*drive-.195f*sink,.13f*kick-.12f*load+.135f*drive);
            hip.localPosition=Vector3.Lerp(hip.localPosition,hipRest+shift,weight);
            hip.localRotation=Quaternion.Slerp(hip.localRotation,Quaternion.Euler(0,twist*.42f,bank*.32f),weight);
            chestJoint.rotation=Quaternion.Slerp(chestJoint.rotation,facing*Quaternion.Euler(lean,twist,bank),weight);
            patientHead.rotation=Quaternion.Slerp(patientHead.rotation,facing*Quaternion.Euler(6+lean*.36f+15*tuck,twist*.19f,bank*.39f),weight);

            void Plant(string name,float side){
                var top=hip.Find(name);
                var knee=top.GetChild(0);
                var foot=knee.GetChild(0);
                var goal=hipRest+top.localPosition+knee.localPosition+foot.localPosition;
                bool lead=side>0;
                float fold=lead?tuck:E(2.08f,2.39f)*(1-E(2.46f,Touchdown+.07f));
                goal+=new Vector3(side*(.07f*load+.13f*fold+.094f*drive),fold*(lead?.58f:.35f),
                    (lead?.30f:-.47f)*fold+(lead?.23f:-.19f)*drive);
                new HororaTumble.Limb(top,knee,foot).Reach(transform,goal,new Vector3(side*.38f,0,1),weight,true);
                foot.rotation=Quaternion.Slerp(foot.rotation,facing*Quaternion.Euler((lead?-14:43)*fold,side*11,0),weight);
            }
            Plant("LegR0",1);
            Plant("LegL0",-1);

            // The elbow leads the cut. Keep the blade behind it until the last part of the fall.
            var saw=chestJoint.Find("AuxR");
            var mid=saw.GetChild(0);
            var grip=mid.GetChild(0);
            float pitch=-68-33*load-64*rise+105*strike+12*rebound;
            float yaw=48+11*load-4*rise-65*strike+16*rebound;
            var wrist=transform.InverseTransformPoint(saw.position)+
                Quaternion.Euler(-67-27*load-58*rise+117*E(2.42f,Touchdown),yaw,0)*Vector3.down*.85f;
            var bladePose=Quaternion.Euler(pitch,yaw,-13);
            // Keep the blade on the tile while the knees absorb the landing.
            wrist.y=Mathf.Max(wrist.y,.032f-(bladePose*SawBladeTip).y);
            new HororaTumble.Limb(saw,mid,grip).Reach(transform,wrist,new Vector3(1,-.36f,-.35f),weight);
            grip.rotation=Quaternion.Slerp(grip.rotation,facing*bladePose,weight);
            var free=chestJoint.Find("AuxL");
            var elbow=free.GetChild(0);
            var guard=new Vector3(-.74f-.28f*drive,1.23f+.52f*tuck-.41f*drive,.56f+.31f*tuck-.69f*drive);
            // Catch the landing on the spare palm, then push the shoulder back up.
            float brace=E(Touchdown-.16f,Touchdown+.06f)*(1-E(Touchdown+.19f,Touchdown+.57f));
            var palm=elbow.GetChild(0);
            guard=Vector3.Lerp(guard,new Vector3(-.47f,.26f,.64f),brace);
            new HororaTumble.Limb(free,elbow,palm).Reach(transform,guard,new Vector3(-1,-.24f,-.4f),weight);
            palm.rotation=Quaternion.Slerp(palm.rotation,facing*Quaternion.Euler(-38,20,6),weight*brace);
            for(int i=0;i<2;i++){
                float side=i==0?1:-1;
                float counter=side*(32*kick-28*tuck+38*drive);
                shoulders[i].localRotation=Quaternion.Slerp(shoulders[i].localRotation,
                    Quaternion.Euler(counter+14*load,side*18-twist*.5f,side*(24+19*tuck-11*drive)),weight);
                elbows[i].localRotation=Quaternion.Slerp(elbows[i].localRotation,
                    Quaternion.Euler(-26-27*tuck+counter*.55f,side*12,side*16),weight);
                wrists[i].localRotation*=Quaternion.Euler(weight*(18*kick-24*drive),0,weight*side*15*sink);
            }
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
                // Explosive takeoff, compact apex, then a steep accelerated drop.
                float travel=u+.42f*u*(1-u);
                float lift=4.06f*u*(1-u)*(1+.94f*u*u*u);
                transform.position=Vector3.Lerp(strikeOrigin,leapTile,travel)+Vector3.up*lift;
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
                float focus=airborne?1+Mathf.InverseLerp(LightLock,Touchdown,attackTime):attackTime/LightLock;
                lightMark.Draw(lightTarget,DirectRadius,focus,SurgeonMark.Track);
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
                   &&player.ComboImpact(this,null,direct?25:10,direct?.5f:.32f,push:direct?2f:1.15f)){
                    contact=true;
                    SurgeonHitFX(player.transform.position);
                }
            }
            if(age>=WaveTime)wavePassed=true;
            if(age<1.08f)return;
            CancelSpotlight();
            attacking=false;
            cooldown=.42f;
            StartReturn(ReturnMove.Land,contact);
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
