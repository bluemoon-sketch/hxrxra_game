using System.Collections;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    internal sealed partial class CorridorPatients {
        internal Transform OxygenBed=>oxygen.bed;
        internal Vector3 MaskPosition=>oxygen.head.position;
        internal Vector3 Landing=>OxygenBed.TransformPoint(0,-.67f,1.98f);
        Transform[] ties;

        internal void EmptyOxygenBed(){
            oxygen.root.gameObject.SetActive(false);
            foreach(Transform part in oxygen.bed)
                if(part.name=="Ward linen")part.gameObject.SetActive(false);
        }

        // Sample() rebuilds the resting pose before each frame of the breakout.
        internal void TearFree(float t){
            ties??=oxygen.bed.Cast<Transform>().Where(part=>part.name=="Ward linen").ToArray();
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float Jerk(float at)=>E(at-.14f,at)*(1-E(at,at+.21f));
            float tug=Jerk(.08f)+Jerk(.67f)+Jerk(1.28f);
            float sit=E(1.36f,1.94f),coil=E(1.87f,2.22f),leap=E(2.22f,2.82f);
            float brace=coil*(1-E(2.69f,2.91f));
            float arc=Sin(PI*leap);
            var a=oxygen;
            a.root.localPosition=new Vector3(.036f*tug,.146f+.087f*tug+.05f*sit+.71f*arc,
                .13f*sit+.27f*coil+1.58f*leap);
            var upright=Quaternion.Euler(6+12*arc,90*E(2.48f,2.86f),0);
            a.hip.localRotation=Quaternion.Slerp(a.hip.localRotation,Quaternion.Euler(-10,176,4),sit);
            a.hip.localRotation=Quaternion.Slerp(a.hip.localRotation,upright,E(1.92f,2.44f));
            a.chest.localRotation=Quaternion.Euler(-51+24*tug+78*sit-19*leap,8*tug+18*brace,4*tug);
            a.neck.localRotation=Quaternion.Euler(16-30*tug-28*sit,-13+14*sit,0);
            a.head.localRotation=Quaternion.Euler(3-13*tug,-22+59*sit-29*coil,7-13*tug);
            float free=E(.39f,.78f);
            void Flail(Limb arm,int sign){
                var shoulder=arm.top.localRotation;
                var elbow=arm.mid.localRotation;
                arm.Fold(14+32*sit+12*tug+sign*16*arc,-28*brace,-sign*(65-43*sit+21*tug),0);
                arm.top.localRotation=Quaternion.Slerp(shoulder,arm.top.localRotation,free);
                arm.mid.localRotation=Quaternion.Slerp(elbow,arm.mid.localRotation,free);
            }
            Flail(a.left,1);Flail(a.right,-1);
            a.legL.Fold(-86*sit+71*leap,7+74*brace,-7,0);
            a.legR.Fold(-79*sit+81*leap,11+85*brace,5,0);
            // Release the chest tie, then the ankle tie. Each loose hem whips
            // around its remaining anchor before sliding down behind the rail.
            for(int i=0;i<ties.Length;i++){
                var tie=ties[i];
                float at=i==0?.67f:1.28f;
                float rip=E(at,at+.24f),fall=E(at+.2f,at+.66f);
                float sign=i==0?1:-1;
                var axis=Vector3.right*(.49f*sign);
                tie.localRotation=Quaternion.Euler(0,12*sign*fall,-sign*(109*rip+104*fall));
                tie.localPosition=Vector3.forward*(i==0?.025f:-.615f)+axis-tie.localRotation*axis+
                    Vector3.up*(.075f*tug*(1-rip)-fall*1.26f);
                if(fall>=1)tie.gameObject.SetActive(false);
            }
        }
    }

    public sealed partial class WardMonster {
        internal void FirstStrides(){
            if(Time.deltaTime>0)MoveToward(tour.player.transform.position,Time.deltaTime);
        }

        internal void EscapeBed(Vector3 position){
            // Awake samples home on the first activation of a dormant floor.
            transform.SetPositionAndRotation(position,Quaternion.LookRotation(Vector3.back));
            home=position;
            homeFacing=Quaternion.LookRotation(Vector3.back);
            patrol=System.Array.Empty<Vector3>();
            tour.FinishPatientRecovery(upperKind);
            gameObject.SetActive(true);
            breakoutDistance=BreakoutRange;
            Play("Launch",0,true);
            Track(tour.player.transform.position);
        }
    }

    public sealed partial class HospitalTour {
        const int OxygenBit=1<<(int)UpperKind.Oxygen;
        WardMonster oxygenHunter;
        bool oxygenReleased,tearingFree,framingBreakout;
        internal bool FramingBreakout(WardMonster actor)=>framingBreakout&&actor==oxygenHunter;
        float escapeTime;
        bool OxygenDead=>(defeatedUpper&OxygenBit)!=0;
        internal bool FreedOxygen(WardMonster actor)=>oxygenReleased&&actor==oxygenHunter;

        void ClearOxygenBed(){
            oxygenReleased=true;
            corridorPatients.EmptyOxygenBed();
            bedVoices[1].Stop();
        }
        bool CheckOxygenEscape(){
            if(oxygenReleased||!oxygenHunter||neuroPhase!=NeuroPhase.Clear||!neuroDoor.Open||player.Stepping)return false;
            var p=player.transform.position;
            if(Abs(p.x-7)>1.45f||p.z>35.43f||p.z<32.2f)return false;
            StartCoroutine(BreakOxygenTies());
            return true;
        }

        IEnumerator BreakOxygenTies(){
            if(!progress.secondFloorMapOpened)yield return ShowEscapeRoute();
            InSequence=tearingFree=true;
            player.PrepareForBite();
            var view=player.view;
            float lens=view.fieldOfView;
            var beam=player.flashlight;
            float power=beam.intensity;
            var start=view.transform.position;
            var rotation=view.transform.rotation;
            var bed=corridorPatients.OxygenBed;
            var snap=Resources.Load<AudioClip>("Grip/BindingSnap");
            var tear=Resources.Load<AudioClip>("Grip/Release");
            var land=Resources.Load<AudioClip>("WardAudio/SpiderLand");
            var sound=bedVoices[1];
            sound.Stop();
            sound.maxDistance=20;
            sound.minDistance=3.5f;
            int count=0;
            bool lunged=false;
            try{
                var from=player.transform.position;
                var to=new Vector3(from.x,from.y,Min(from.z,34.04f));
                var turnFrom=player.transform.rotation;
                player.yaw=-90;player.pitch=6;
                var turnTo=Quaternion.Euler(0,player.yaw,0);
                beam.enabled=true;
                for(escapeTime=0;escapeTime<2.88f;escapeTime+=Time.deltaTime){
                    float t=escapeTime;
                    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
                    player.transform.SetPositionAndRotation(Vector3.Lerp(from,to,E(.08f,.86f)),Quaternion.Slerp(turnFrom,turnTo,E(.08f,.61f)));
                    if(count<3&&t>=count*.6f){
                        sound.pitch=1.07f-.10f*count;
                        sound.PlayOneShot(snap,1);
                        if(count==2)sound.PlayOneShot(tear,.63f);
                        count++;
                    }
                    if(!lunged&&t>1.68f){
                        lunged=true;
                        sound.PlayOneShot(bedClips[1][0],.93f);
                    }
                    var focus=bed.position+Vector3.up*.36f;
                    if(t<.46f){
                        // First hear the binding strain from offscreen, then whip toward the landing.
                        var turn=Quaternion.LookRotation(new Vector3(1,1.34f,34)-start);
                        view.transform.SetPositionAndRotation(start,Quaternion.Slerp(rotation,turn,E(.065f,.45f)));
                        beam.transform.SetPositionAndRotation(start,view.transform.rotation);
                        if(t>.35f)player.SetPlayerVisible(false);
                        yield return null;
                        continue;
                    }
                    float rise=E(1.42f,2.06f),jump=E(2.08f,2.83f);
                    float shake=Sin(82*t)*Exp(-14*Max(0,t-(.07f+(count-1)*.60f)));
                    var eye=bed.TransformPoint(1.06f+1.15f*jump,1.06f-.44f*rise+.18f*jump,1.43f+.56f*rise+.26f*jump);
                    focus=Vector3.Lerp(focus,bed.TransformPoint(0,.57f,.32f),rise);
                    focus=Vector3.Lerp(focus,corridorPatients.MaskPosition-Vector3.up*.25f,E(1.76f,2.28f));
                    var aim=Quaternion.LookRotation(focus-eye)*Quaternion.Euler(1.3f*shake,0,-4+4*rise+shake);
                    view.fieldOfView=Lerp(53,63,jump)-4*shake;
                    FrameNeuroShot(eye,aim);
                    beam.intensity=Clamp((focus-eye).sqrMagnitude*2.25f,1.4f,power);
                    yield return null;
                }
                tearingFree=false;
                ClearOxygenBed();
                cues.PlayOneShot(land,.48f);
                oxygenHunter.EscapeBed(corridorPatients.Landing);
                // Follow the first strides before the corridor furniture hides the runner.
                framingBreakout=true;
                const float launch=10f/30;
                for(float t=0;t<launch+.60f;t+=Time.deltaTime){
                    float run=Clamp01((t-launch)/.60f);
                    if(t>=launch)oxygenHunter.FirstStrides();
                    var eye=bed.TransformPoint(2.21f+1.63f*run,.80f-.22f*run,2.25f+.37f*run);
                    var focus=Vector3.Lerp(oxygenHunter.PatientHealthAnchor-Vector3.up*.72f,
                        oxygenHunter.transform.position+Vector3.up*.81f,SmoothStep(0,1,t/launch));
                    var aim=Quaternion.LookRotation(focus-eye);
                    view.fieldOfView=63+6*run;
                    FrameNeuroShot(eye,aim*Quaternion.Euler(2*Sin(60*t)*Exp(-13*t),0,-3*run));
                    yield return null;
                }
            }finally{
                framingBreakout=tearingFree=false;
                sound.pitch=1;
                player.ShowEquipment(true);
                player.SetPlayerVisible(true);
                view.fieldOfView=lens;
                beam.enabled=player.lightOn;
                beam.intensity=power;
                player.PlaceCamera(1);
                InSequence=false;
                resumeFrame=Time.frameCount;
            }
        }

        internal void DefeatOxygen(){
            if(ReadControls){
                progress.defeatedUpper|=OxygenBit;
                MarkProgressChanged();
            }
            StartCoroutine(OxygenAftermath());
        }
        IEnumerator OxygenAftermath(){
            float speakAt=Time.time+.5f;
            while(Time.time<speakAt||BlockInput||player.Busy){
                if(ending||player.hp<=0||level!=1)yield break;
                yield return null;
            }
            if(!ending&&player.hp>0&&level==1)
                opening.Begin(player,ArrivalDialogue.Scene.OxygenDefeated);
        }
    }
}
