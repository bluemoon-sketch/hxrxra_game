using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        HororaTumble surgeonDodge;
        HororaTumble.Recovery recovery;
        float startle,listen,braceWall;
        float dodgeArm,shieldFace;

        // Pose a visual copy of the surgeon. Keep the combat actor in theatre.
        sealed class SurgeonReach {
            readonly Transform shoulder,elbow,wrist;
            readonly Vector3 upper,lower;
            readonly float armScale;
            public readonly GameObject actor;
            readonly Transform head;
            public SurgeonReach(Transform parent,Vector3 at,bool saw=false){
                actor=Instantiate(Resources.Load<UpperWardRoster>("UpperWardRoster").surgeon,parent,false);
                actor.name="Surgeon through partition";
                actor.transform.position=at+new Vector3(1.24f,-1.7f,-.17f);
                actor.GetComponent<Animation>().enabled=false;
                var skin=actor.GetComponent<SkinnedMeshRenderer>();
                skin.updateWhenOffscreen=true;
                head=System.Array.Find(skin.bones,b=>b.name=="Head");
                var limb=saw?"AuxR":"AuxL";
                shoulder=System.Array.Find(skin.bones,b=>b.name==limb);
                elbow=shoulder.Find(limb+"Mid");
                wrist=elbow.Find(limb+"Tip");
                upper=elbow.localPosition;
                lower=wrist.localPosition;
                armScale=saw?2.48f:2.24f;
                actor.SetActive(false);
            }

            public void Peer(Vector3 hole,Material glare,float u){
                float lean=Soft(u/.35f)*(1-Soft((u-.73f)/.27f));
                float turn=Soft((u-.34f)/.28f);
                actor.SetActive(true);
                actor.transform.rotation=Quaternion.Euler(0,-90,0);
                head.localRotation=Quaternion.Euler(-18*lean,6-11*turn,12*lean);
                var target=hole+new Vector3(.97f-.45f*lean,-.10f+.095f*lean,.09f-.14f*lean+.052f*turn);
                actor.transform.position+=target-head.position;
                glare.SetFloat("_Reveal",Soft((u-.12f)/.2f)*(1-Soft((u-.74f)/.16f)));
            }

            // Feed the arm through the hole from behind the partition. Only the shoulder
            // translates. The elbow and wrist retain their bind offsets throughout the shot.
            void Reach(Vector3 hole,Vector3 aim,Vector3 bend,float depth,Quaternion grip){
                shoulder.localScale=Vector3.one*armScale;
                wrist.localScale=Vector3.one*(1.78f/armScale);
                var axis=aim.normalized;
                var offset=Vector3.ProjectOnPlane(bend,axis);
                float upperLength=upper.magnitude*armScale,lowerLength=lower.magnitude*armScale;
                var upperSpan=(axis*upperLength+offset).normalized*upperLength;
                var lowerSpan=(axis*lowerLength-offset).normalized*lowerLength;
                float behind=Max(.16f,depth-upperSpan.x-lowerSpan.x);
                float joint=behind+upperSpan.x;
                // Pivot about whichever segment is actually passing through the opening.
                var origin=joint<=0 ? upperSpan*(behind/upperSpan.x)
                    : lowerSpan*(joint/lowerSpan.x)-upperSpan;
                // Carry tool roll up the forearm instead of wringing the glove at its cuff.
                var fore=Quaternion.FromToRotation(grip*lower,lowerSpan)*grip;
                var arm=Quaternion.FromToRotation(fore*upper,upperSpan)*fore;
                shoulder.SetPositionAndRotation(hole+origin,arm);
                elbow.rotation=fore;
                wrist.rotation=grip;
            }

            // AuxRTip includes the bone saw. Align its long axis and roll the flat of the
            // blade into each cut independently of the elbow's arc.
            static readonly Quaternion sawBind=Quaternion.Inverse(Quaternion.LookRotation(
                new Vector3(.205f,-.968f,.146f),new Vector3(.675f,.248f,.695f)));
            public void Saw(Vector3 hole,float t){
                actor.SetActive(true);
                float Beat(float a,float b)=>Soft((t-a)/(b-a));
                float reach=Beat(0,.32f)*(1-Beat(1.76f,2.18f));
                float across=Beat(.34f,.73f),wind=Beat(.76f,1.04f),back=Beat(1.04f,1.48f);
                float cut=Sin(PI*across),chop=Sin(PI*back);
                float side=-.64f+1.54f*across-1.48f*back;
                var aim=new Vector3(-1.94f-.61f*cut+.36f*wind-.97f*chop,
                    -.16f-.17f*across+.37f*wind-.95f*back,.22f+side);
                var bend=new Vector3(0,.28f+.13f*wind,-.13f*side);
                var dir=new Vector3(-1,-.14f+.19f*wind-.40f*back,.75f*side);
                // Thread the blade through the opening on the same axis as the forearm.
                float clear=Soft((reach-.53f)/.44f);
                Reach(hole,Vector3.Lerp(dir,aim,clear),bend*clear,Lerp(1.5f,.14f+aim.x,reach),Quaternion.AngleAxis(-27+84*wind-32*back,dir)*
                    Quaternion.LookRotation(dir,Vector3.up)*sawBind);
            }

            public void Sweep(Vector3 hole,float time){
                actor.SetActive(true);
                float thrust=Soft(time/.27f)*(1-Soft((time-1.94f)/.39f));
                float slash=Soft((time-.33f)/.37f);
                float recoil=Soft((time-.7f)/.34f);
                float lunge=Soft((time-1.04f)/.32f);
                float rake=Soft((time-1.33f)/.44f);
                float pull=Soft((time-1.77f)/.49f);
                float side=.56f*slash-.97f*recoil+.97f*lunge-.78f*rake;
                float down=.13f+.33f*slash-.43f*recoil+.24f*lunge+.18f*rake;
                float length=1.34f+.27f*slash-.78f*recoil+1.36f*lunge-.25f*rake;
                var aim=new Vector3(-length, -down,side+.075f*Sin(17*time));
                var bend=new Vector3(0,.22f+.11f*Sin(6*time),-.20f+.28f*slash-.11f*rake);
                var swipe=new Vector3(-1,-.15f-.46f*rake,side*1.38f);
                Reach(hole,aim,bend,Lerp(1.34f,.18f+aim.x,thrust),Quaternion.AngleAxis(33*Sin(7*time)+70*pull,swipe)*
                    Quaternion.FromToRotation(lower,swipe));
            }
        }

        IEnumerator TreatmentBreach(){
            var body=player.transform;
            var parent=trialMonitor.parent.parent.parent;
            var room=damagedStation=new TreatmentDamage(this);
            var arm=new SurgeonReach(parent,room.breach);
            var clipA=Resources.Load<AudioClip>("Foley/HeavyHitA");
            var clipB=Resources.Load<AudioClip>("Foley/HeavyHitB");
            var quake=Resources.Load<AudioClip>("Foley/FilmCeilingQuake");
            var stone=Resources.Load<AudioClip>("Foley/CastTileBreak");
            var crash=Resources.Load<AudioClip>("PatientEscape/Breach");
            float last=-10,force=0;
            int strikes=0;
            void Hit(float power,AudioClip layer,float gain){
                last=Time.time;
                force=power;
                cues.PlayOneShot(++strikes%2==0?clipA:clipB,Min(.95f,.72f*power));
                cues.PlayOneShot(layer,gain);
            }
            void Frame(Vector3 eye,Vector3 aim,float fov){
                float dt=Time.time-last;
                float residual=Exp(-4.6f*dt)+.32f*Exp(-2.9f*dt)*Abs(Sin(13*dt));
                float shake=force*residual;
                var offset=new Vector3(.044f*Sin(dt*69),.063f*Cos(dt*91),.033f*Sin(dt*109))*shake;
                FilmShot(eye+offset,aim,fov+2*shake,1.52f*shake);
            }
            IEnumerator Talk(ArrivalDialogue.Scene scene){
                opening.Begin(player,scene);
                while(opening.BlocksInput)yield return null;
            }

            var stand=new Vector3(.32f,.012f,2.45f);
            var start=body.position;
            var side=new Vector3(.91f,1.44f,1.65f);
            var face=stand+new Vector3(.04f,1.38f,0);
            player.flashlight.intensity*=1.66f;
            yield return Shot(.85f,u=>{
                float rise=Soft(u/.83f);
                trialSeat.sit=1-rise;
                body.position=Vector3.Lerp(start,stand,rise);
                body.rotation=Quaternion.Euler(0,90+19*rise,0);
                room.RollChair(Soft((u-.15f)/.85f));
                Frame(Vector3.Lerp(new Vector3(.62f,1.16f,1.22f),side,rise),face-Vector3.up*.33f*(1-rise),54);
            });
            trialSeat=null;
            yield return Talk(ArrivalDialogue.Scene.TrialVow);
            yield return new WaitForSeconds(.7f);
            surgeonDodge=new HororaTumble(player);
            Hit(1.04f,quake,.87f);
            yield return Shot(.79f,u=>{
                startle=Soft(u/.13f)*(1-Soft((u-.15f)/.75f));
                listen=.60f*Soft((u-.26f)/.72f);
                body.rotation=Quaternion.Euler(0,109-16*listen,0);
                Frame(side,face,54);
            });
            yield return Talk(ArrivalDialogue.Scene.TrialBang);

            var eye=new Vector3(-1.32f,1.69f,3.21f);
            var aim=room.breach-Vector3.up*.23f;
            yield return Shot(1,u=>{
                listen=.60f+.4f*Soft(u);
                body.rotation=Quaternion.Euler(0,99-10*Soft(u),0);
                Frame(eye,aim,56-6*Soft(u));
            });
            Hit(1.38f,quake,.84f);
            var recoil=stand+new Vector3(-.31f,0,.18f);
            player.Animate("Walk",.08f);
            var walk=player.animationPlayer["Walk"];
            yield return Shot(.48f,u=>{
                float step=Soft((u-.09f)/.91f);
                walk.speed=-1.52f*Sin(PI*step);
                listen=1-step;
                braceWall=Soft(u/.34f)*(1-.32f*step);
                body.SetPositionAndRotation(Vector3.Lerp(stand,recoil,step),Quaternion.Euler(0,89-15*step,0));
                Frame(eye,aim,50);
            });
            player.Animate("Idle",.12f);
            Hit(1.65f,stone,.65f);
            yield return Shot(.79f,u=>{
                float recover=Soft((u-.12f)/.86f);
                braceWall=(.68f+.32f*Soft(u/.12f))*(1-.81f*recover);
                listen=.7f*recover;
                body.rotation=Quaternion.Euler(0,74+22*recover,0);
                Frame(eye,aim,50-5*Soft(u));
            });
            Hit(1.48f,stone,.89f);
            room.Crack(1);
            var detail=new Vector3(.35f,1.51f,2.00f);
            yield return Shot(.52f,u=>Frame(detail,room.breach,47-6*Soft(u)));
            Hit(1.32f,stone,.74f);
            yield return Shot(.36f,u=>Frame(detail,room.breach,41));
            room.Crack(2);
            Hit(1.56f,crash,.84f);
            var close=room.breach-Vector3.right*1.06f;
            yield return Shot(.86f,u=>{
                room.Scatter(u,0,19);
                Frame(Vector3.Lerp(detail,close,Soft(u)),room.breach,41-7*Soft(u));
            });
            var skin=arm.actor.GetComponent<SkinnedMeshRenderer>();
            var original=skin.sharedMaterial;
            var glare=sceneAssets.Own(new Material(Resources.Load<Shader>("SurgeonGlare")));
            glare.SetTexture("_BaseMap",original.GetTexture("_BaseMap"));
            skin.sharedMaterial=glare;
            yield return Shot(1.76f,u=>{
                arm.Peer(room.breach,glare,u);
                Frame(close,room.breach,34-6*Soft(u));
            });
            arm.actor.SetActive(false);
            skin.sharedMaterial=original;
            arm.actor.transform.SetPositionAndRotation(room.breach+new Vector3(1.24f,-1.7f,-.17f),Quaternion.identity);
            for(int i=0;i<2;i++){
                Hit(1.15f+.18f*i,stone,.64f);
                yield return Shot(.31f,u=>{
                    room.Scatter(u*.31f,19+8*i,8);
                    Frame(eye,aim,49);
                });
            }
            Hit(1.78f,crash,.94f);
            listen=braceWall=0;
            var away=new Vector3(-1.38f,.014f,2.81f);
            // Recoil left under the first swipe, then twist the other shoulder away
            // and catch the stumbling second step with the free hand.
            recovery=new HororaTumble.Recovery(surgeonDodge,recoil,away,body.rotation,false,
                (.38f,.28f,-.19f,-21,.94f),(.66f,.42f,-.12f,-8,.41f),
                (1.03f,.46f,-.09f,4,.18f),(1.32f,.74f,.12f,32,.54f),
                (1.56f,.92f,.055f,12,.88f),(1.91f,1,0,-8,.25f),(2.34f,1,0,0,0));
            yield return Shot(2.38f,u=>{
                float t=u*2.38f;
                arm.Sweep(room.breach,t);
                if(t<.9f)room.Scatter(t);
                shieldFace=.78f*Soft(t/.19f)*(1-Soft((t-.36f)/.47f))+
                    .56f*Soft((t-.93f)/.30f)*(1-.65f*Soft((t-1.47f)/.68f));
                recovery.Move(t,shieldFace,cues);
                float distance=Soft(t/2.08f);
                Frame(new Vector3(-.92f-.93f*distance,1.56f,4.22f),new Vector3(.68f-.64f*distance,1.24f,2.44f),64+4*distance);
            });
            recovery=null;
            Destroy(arm.actor);
            room.Scatter(1);
            player.Animate("Idle",.1f);
            var lastEye=new Vector3(-2.95f,1.72f,3.72f);
            var lastAim=new Vector3(.55f,1.20f,2.25f);
            yield return Shot(1,u=>{
                shieldFace=.20f*(1-Soft(u));
                Frame(lastEye,lastAim,48);
            });
            int beat=0;
            float[] beats={0,1.04f,1.38f,1.72f,2.54f};
            var finish=new Vector3(-2.35f,.02f,2.83f);
            recovery=new HororaTumble.Recovery(surgeonDodge,away,finish,body.rotation,true,
                (.33f,.15f,.025f,6,.21f),(.73f,.19f,0,-4,.04f),
                (1.39f,.41f,.05f,11,.28f),(1.96f,.57f,-.09f,-12,.35f),
                (2.52f,.60f,-.10f,-10,.18f),(2.92f,.93f,-.04f,-24,.69f),
                (3.34f,1,0,0,0));
            bool scrape=false,land=false,ring=false;
            yield return Shot(4.23f,u=>{
                float t=4.23f*u;
                while(beat<beats.Length&&t>=beats[beat]){
                    bool final=beat==4;
                    Hit(final?2.05f:1.18f+.12f*beat,final?crash:stone,final?.96f:.44f);
                    room.Crack(3+beat++);
                }
                for(int i=0;i<beat;i++){
                    float elapsed=t-beats[i];
                    if(elapsed<1)room.Scatter(elapsed,i*7,i==4?10:7);
                }
                float fall=t-beats[4];
                if(fall>=0){
                    if(!scrape){scrape=true;FilmSound("Foley/CastScrape",.61f);}
                    room.Topple(fall);
                    if(fall>=.71f&&!land){land=true;Hit(1.12f,quake,.72f);}
                    if(fall>=1.14f&&!ring){ring=true;FilmSound("Foley/ClangA",.33f);}
                }
                float step=.19f*Soft(t/.62f)+.37f*Soft((t-1)/1.18f)+.44f*Soft((t-2.54f)/.66f);
                float cover=.19f*Soft(t/.23f)+.33f*Soft((t-1.03f)/.86f)+.36f*Soft(fall/.16f);
                recovery.Move(t,cover*(1-Soft((fall-.24f)/.72f)),cues);
                if(fall<.52f)
                    Frame(lastEye-Vector3.right*.34f*step,lastAim-Vector3.up*.61f*Soft((fall+.03f)/.93f),48+6*step);
                else{
                    float drop=Soft((fall-.52f)/1.12f);
                    Frame(new Vector3(-1.97f,1.04f-.33f*drop,3.41f),
                        Vector3.Lerp(new Vector3(-.35f,.61f,2.51f),new Vector3(-1.17f,.04f,2.55f),drop),62-9*drop);
                }
            });
            room.Topple(2);
            recovery=null;
            player.Animate("Idle",.1f);
            shieldFace=0;
            surgeonDodge=null;
            Physics.SyncTransforms();
            player.flashlight.intensity*=.34f;
            yield return Shot(1.4f,u=>{
                Frame(new Vector3(-1.67f,.67f,2.85f),new Vector3(-1.14f,.017f,2.55f),46-9*Soft(u));
            });
        }
    }
}
