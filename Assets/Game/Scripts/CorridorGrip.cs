using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const int gripTaps=GripGauge.RequiredClicks;
        Transform grabBed;
        CorridorPatients corridorPatients;
        bool escapedGrip,gripped,showGripGauge;
        int gripClicks;
        float gripTime,gripPull,gripReach,gripPose;
        const float pullAt=.16f,breakFreeAt=.215f,pullPeak=.305f;
        const float drawBarAt=.67f,raiseBarAt=drawBarAt+.44f,gripContact=raiseBarAt+.22f;
        Vector3 releasedWrist,releasedAxis;
        float counterTime=-1;
        bool counterHit;
        AudioClip gripGrab,gripLoop,gripTug,gripRelease,gripSting,gripSnarl;
        Texture2D letGoBubble;
        AudioSource scopeVoice;
        AudioClip scopeBite,scopeBiteB;

        void PrepareCorridor(){
            var beds=CorridorBeds.Place(floors[1].transform);
            grabBed=beds[0];
            var scopeBench=endoscopy.transform.Find("Scope Room II - Procedure/ScopeBench");
            corridorPatients=new CorridorPatients(beds,upperActors,scopeBench);
            scopeHunter=System.Array.Find(upperActors,m=>m.upperKind==UpperKind.Scope);
            PrepareBedVoices(beds);
            scopeVoice=corridorPatients.ScopeHead.gameObject.AddGameAudio();
            scopeVoice.playOnAwake=false;
            scopeVoice.spatialBlend=1;
            scopeVoice.dopplerLevel=0;
            scopeVoice.rolloffMode=AudioRolloffMode.Linear;
            scopeVoice.minDistance=1.6f;
            scopeVoice.maxDistance=6;
            scopeVoice.volume=.62f;
            scopeBite=Resources.Load<AudioClip>("Grip/ScopeBite");
            scopeBiteB=Resources.Load<AudioClip>("Grip/ScopeBiteB");
            // The oxygen patient is lying in bed for this encounter.
            foreach(var actor in upperActors)
                if(actor.upperKind==UpperKind.Oxygen){
                    oxygenHunter=actor;
                    actor.gameObject.SetActive(false);
                    if(OxygenDead)ClearOxygenBed();
                }
            gripGrab=Resources.Load<AudioClip>("Grip/Grab");
            gripSting=Resources.Load<AudioClip>("Grip/Sting");
            gripSnarl=Resources.Load<AudioClip>("Grip/Snarl");
            gripLoop=Resources.Load<AudioClip>("Grip/Struggle");
            gripTug=Resources.Load<AudioClip>("Grip/Pull");
            gripRelease=Resources.Load<AudioClip>("Grip/Release");
            letGoBubble=Resources.Load<Texture2D>("HororaLetGo");
        }

        void DrawGripBubble(){
            if(Event.current.type!=EventType.Repaint)return;
            bool pulling=counterTime>=0;
            // "꺄락!" at contact, "이거 놔!" as the elbow snaps back.
            float age=pulling?counterTime-pullAt:gripTime-.36f;
            float duration=pulling?.69f:.91f;
            var bubble=pulling?letGoBubble:yelpBubble;
            if(!bubble||age<=0||age>=duration)return;
            bubble=localizedPrint.Read(bubble);
            var view=player.view;
            // In this close shot the crown can touch the frame. Point the lower-left
            // spike toward the temple and keep the hand, patient and gauge clear.
            var p=view.WorldToScreenPoint(head.position+view.transform.right*.24f+Vector3.up*.105f);
            if(p.z<=0)return;
            float pop=Phase(age,0,.075f)*(1+.12f*Mathf.Sin(Mathf.PI*Phase(age,0,.19f)));
            float w=(pulling?238:190)*Mathf.Min(Screen.height/720f,Screen.width/1280f)*pop;
            float h=w*bubble.height/bubble.width;
            var rect=new Rect(Mathf.Clamp(p.x,6,Screen.width-w-6),Mathf.Clamp(Screen.height-p.y-h,6,Screen.height-h-6),w,h);
            var tint=GUI.color;
            GUI.color=new Color(1,1,1,1-Phase(age,duration-.14f,duration));
            GUI.DrawTexture(rect,bubble);
            GUI.color=tint;
        }

        void CheckGrip(){
            if(!grabBed||player.hp<=0||level!=1)return;
            if(CheckOxygenEscape())return;
            if(!bedsSeen){
                var p=player.transform.position;
                if(p.z<41.55f&&p.z>37.8f&&Mathf.Abs(p.x-1)<2.7f&&!player.Busy){
                    StartCoroutine(ShowLandingBeds());
                    return;
                }
            }
            if(escapedGrip)return;
            // Span the whole south passage down to the wall. Height is
            // deliberately ignored so a running jump still triggers the grab.
            var local=grabBed.InverseTransformPoint(player.transform.position);
            if(local.x< -2.8f||local.x>-.48f||local.z<-.2f||local.z>.82f)return;
            StartCoroutine(CorridorGrab());
        }

        void PoseCorridor(){
            if(!gripped){
                corridorPatients.Sample(0,0,Vector3.zero,escapedGrip?1:0);
                if(tearingFree)corridorPatients.TearFree(escapeTime);
                else RestlessBeds();
                bool canStart=!BlockInput&&!onTitle&&!ending&&!Hidden&&player.hp>0&&Time.timeScale>0;
                if(filmProgress!=FilmStage.Fresh){UpdateScopePatient(canStart);return;}
                // Each take has its own second attack accent.
                bool heavy=scopeVoice.clip==scopeBite;
                if(corridorPatients.ReactToApproach(player.transform.position,Time.time,canStart,heavy?1.20f:1.06f)){
                    scopeVoice.clip=heavy?scopeBiteB:scopeBite;
                    scopeVoice.Play();
                }
                return;
            }
            var body=player.transform;
            float strain=Mathf.Sin(gripTime*9.2f),shudder=Mathf.Sin(gripTime*31);
            float load=Phase(counterTime,0,pullAt);
            float yank=Phase(counterTime,pullAt,pullPeak);
            float draw=Phase(counterTime,.365f,drawBarAt);
            float windup=load-yank,whip=yank-draw;
            float lift=Phase(counterTime,drawBarAt+.04f,raiseBarAt);
            float swing=Phase(counterTime,raiseBarAt,gripContact);
            float follow=Phase(counterTime,gripContact+.045f,gripContact+.31f);
            float brace=lift-swing,drive=swing-follow;
            float recoil=gripPull*gripPose-1.35f*windup+1.5f*whip+brace-2.1f*drive;
            chest.rotation=Quaternion.AngleAxis(gripPose*(-13+5*strain)-13*recoil,body.right)
                *Quaternion.AngleAxis(gripPose*(-16+3*shudder)+12*recoil+15*whip,body.up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis((23+4*strain)*gripPose,body.right)
                *Quaternion.AngleAxis(-13*gripPose-18*whip,body.up)*head.rotation;

            // Drive both rigs from the actual wrist after the shoulder has twisted.
            var wrist=grabBed.TransformPoint(-.81f-.105f*gripPull+.022f*strain,.34f+.048f*strain+.061f*gripPull,.38f+.031f*shudder);
            // Dip against the grip, then rip the elbow up and back before drawing.
            wrist=Vector3.Lerp(wrist,grabBed.TransformPoint(-.765f,.26f,.4f),load);
            wrist=Vector3.Lerp(wrist,body.TransformPoint(.395f,1.41f,.23f),yank);
            wrist=Vector3.Lerp(wrist,body.TransformPoint(.32f,.84f,-.035f),draw);
            wrist=Vector3.Lerp(wrist,grabBed.TransformPoint(-.94f,.805f,.32f),lift);
            wrist=Vector3.Lerp(wrist,grabBed.TransformPoint(-.51f,.55f,.45f),swing);
            wrist=Vector3.Lerp(wrist,grabBed.TransformPoint(-1.03f,.32f,.15f),follow);
            var fingers=.5f*(index.position+little.position)-hand.position;
            var aim=Quaternion.FromToRotation(fingers,grabBed.TransformDirection(.8f,.42f+.7f*whip,.14f))*hand.rotation;
            PoseRightArm(Vector3.Lerp(hand.position,wrist,gripPose),Quaternion.Slerp(hand.rotation,aim,gripPose),
                body.TransformDirection(.95f,-.56f+.65f*whip,-.63f-.6f*whip));
            AlignRightWrist(.35f,gripPose);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                finger.localRotation=Quaternion.Slerp(finger.localRotation,player.closedGrip[i],(.32f+.48f*gripPull+.58f*windup)*gripPose);
            }
            float limp=Mathf.InverseLerp(gripContact+.16f,gripContact+.64f,counterTime);
            // The patient's hand follows the first tug but loses the wrist at peak speed.
            if(counterTime<breakFreeAt){
                releasedAxis=(elbow.position-hand.position).normalized;
                releasedWrist=hand.position+releasedAxis*.037f;
            }
            float kick=Phase(counterTime,breakFreeAt,pullPeak)-Phase(counterTime,pullPeak,.43f);
            // The wrist comes free first. Only the crowbar hit breaks the patient's stare.
            float watch=Phase(counterTime,0,breakFreeAt)*(1-Phase(counterTime,gripContact,gripContact+.32f));
            corridorPatients.Sample(gripReach,gripPull,releasedWrist+grabBed.TransformDirection(.13f,.16f,.075f)*kick,
                limp,releasedAxis,watch,head.position);
            if(counterTime<drawBarAt)return;
            var bar=player.crowbar;
            var contact=corridorPatients.Face+Vector3.up*.065f-grabBed.right*.04f;
            var grip=player.FitToolToHand(1);
            var shaft=bar.TransformPoint(.014f,.649f,0)-grip;
            var raised=Vector3.Slerp(grabBed.right*.74f-Vector3.up*.67f,
                Vector3.up-grabBed.right*.52f,lift);
            var direction=Vector3.Slerp(raised,(contact-grip).normalized,swing);
            direction=Vector3.Slerp(direction,grabBed.right-Vector3.up*.84f,follow);
            hand.rotation=Quaternion.FromToRotation(shaft,direction)*hand.rotation;
            AlignRightWrist(0,1);
            player.FitToolToHand(1);
            if(counterTime>=gripContact&&!counterHit){
                counterHit=true;
                bedVoices[0].Stop();
                if(restless==0)restless=-1;
                if(gripRelease)cues.PlayOneShot(gripRelease,.72f);
                player.BedImpact(contact,-grabBed.right);
            }
            if(counterHit){
                player.DrawBedImpact();
                corridorPatients.Reel(counterTime-gripContact);
            }
        }

        IEnumerator CorridorGrab(){
            InSequence=gripped=true;
            var body=player.transform;
            var view=player.view;
            var cam=view.transform;
            var beam=player.flashlight;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var start=body.position;
            var rotation=body.rotation;
            var stand=grabBed.TransformPoint(-1.14f,0,.55f);
            stand.y=.02f;
            var facing=Quaternion.LookRotation(grabBed.right-grabBed.forward*.55f);
            var loop=grabBed.gameObject.AddGameAudio();
            loop.clip=gripLoop;
            loop.loop=true;
            loop.volume=.94f;
            float freedAt=-1;
            bool recoiling=false;
            bool snarled=false,stung=false;
            gripClicks=0;
            counterTime=-1;
            counterHit=false;
            gripTime=gripPull=0;
            try{
                player.Teleport(start);
                body.rotation=rotation;
                player.ShowEquipment(false);
                beam.enabled=true;
                if(gripGrab)cues.PlayOneShot(gripGrab,1);
                while(!ending&&player.hp>0&&level==1){
                    float t=gripTime;
                    if(!snarled&&t>=.15f){
                        snarled=true;
                        if(gripSnarl)cues.PlayOneShot(gripSnarl,.97f);
                    }
                    if(!stung&&t>=.34f){
                        stung=true;
                        if(gripSting)cues.PlayOneShot(gripSting,.84f);
                    }
                    if(!showGripGauge&&freedAt<0&&t>=.4f){
                        showGripGauge=true;
                        player.Struggle();
                        recoiling=true;
                        if(loop.clip)loop.Play();
                    }
                    if(recoiling&&t>=1.06f){
                        player.Animate("Idle",.14f);
                        recoiling=false;
                    }
                    gripPull=Mathf.MoveTowards(gripPull,0,Time.deltaTime*5.4f);
                    if(showGripGauge&&freedAt<0&&ReadControls&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){
                        gripPull=1;
                        gripClicks++;
                        if(gripTug)cues.PlayOneShot(gripTug,.44f);
                    }
                    if(showGripGauge&&gripClicks>=gripTaps){
                        freedAt=t;
                        loop.Stop();
                        showGripGauge=false;
                    }
                    float release=freedAt<0?0:t-freedAt;
                    if(release>=gripContact+.73f&&counterHit)break;
                    if(freedAt>=0){
                        if(counterTime<breakFreeAt&&release>=breakFreeAt&&gripTug)
                            cues.PlayOneShot(gripTug,.94f);
                        if(counterTime<drawBarAt&&release>=drawBarAt){
                            player.crowbar.gameObject.SetActive(true);
                            player.BeginBedStrike();
                        }
                        counterTime=release;
                        if(release>=drawBarAt)player.SwingBedStrike(gripContact-release);
                    }
                    float hit=release-gripContact;
                    gripReach=Phase(t,.035f,.4f)*(1-Phase(release,breakFreeAt,.445f));
                    gripPose=Phase(t,.12f,.44f)*(1-Phase(hit,.29f,.67f));
                    float shock=Phase(t,.35f,.42f)*(1-Phase(t,.42f,.74f));
                    float retreat=Phase(hit,.05f,.47f);
                    float pull=Phase(release,pullAt,pullPeak);
                    float recoil=pull-Phase(release,.36f,drawBarAt);
                    var offset=grabBed.right*(.09f*shock-.065f*gripPull-.11f*retreat
                        +.055f*(Phase(release,0,pullAt)-pull)-.095f*recoil-.085f*(pull-Phase(release,drawBarAt,raiseBarAt)));
                    // Lean into the rail as the bar comes down.
                    offset+=grabBed.right*(.29f*Phase(release,raiseBarAt-.11f,gripContact)*(1-retreat));
                    body.SetPositionAndRotation(Vector3.Lerp(start,stand,Phase(t,0,.36f))+offset,
                        Quaternion.Slerp(rotation,facing,Phase(t,0,.45f)));

                    // Rush in on contact, then recover to the steady two-shot for the gauge.
                    float focus=Phase(t,.10f,.37f)*(1-Phase(release,breakFreeAt,.57f));
                    float impact=Phase(t,.255f,.365f)*(1-Phase(t,.395f,.63f));
                    var target=Vector3.Lerp(stand+Vector3.up*1.22f,corridorPatients.Face,.45f);
                    target=Vector3.Lerp(target,corridorPatients.Face,.31f*impact);
                    var lens=grabBed.TransformPoint(-1.19f,1.24f,-1.38f+.45f*focus);
                    float shake=(1.2f*shock+.23f*gripPull)*Mathf.Sin(t*73);
                    lens+=grabBed.right*(.08f*impact+.033f*shake)+grabBed.forward*(.10f*impact);
                    float snap=release-breakFreeAt;
                    if(snap>=0)shake+=1.2f*(1-Phase(snap,0,.18f))*Mathf.Sin(snap*70);
                    if(hit>=0)shake+=1.65f*(1-Phase(hit,0,.23f))*Mathf.Cos(hit*94);
                    lens.y+=.035f*shake;
                    target+=(-.14f*grabBed.right+.07f*Vector3.up)*recoil;
                    target.y+=.245f*Phase(release,drawBarAt,raiseBarAt)*(1-Phase(hit,-.17f,.16f));
                    cam.SetPositionAndRotation(lens,Quaternion.LookRotation(target-lens)*Quaternion.Euler(0,0,2.3f*shake));
                    view.fieldOfView=54-14*focus-5*impact;
                    beam.transform.SetPositionAndRotation(lens,cam.rotation);
                    beam.intensity=brightness*.52f;
                    yield return null;
                    gripTime+=Time.deltaTime;
                }
                if(counterHit&&!ending&&player.hp>0&&level==1){
                    escapedGrip=true;
                    if(ReadControls){progress.corridorGrip=1;MarkProgressChanged();}
                }
            }finally{
                loop.Stop();
                Destroy(loop);
                gripped=showGripGauge=false;
                counterTime=-1;
                gripReach=gripPose=gripPull=0;
                view.fieldOfView=wide;
                beam.intensity=brightness;
                beam.enabled=player.lightOn;
                player.ShowEquipment(true);
                if(!ending&&player.hp>0&&level==1){
                    player.Teleport(stand);
                    player.yaw=Quaternion.LookRotation(-grabBed.forward).eulerAngles.y;
                    player.pitch=9;
                    body.rotation=Quaternion.Euler(0,player.yaw,0);
                    player.PlaceCamera(1);
                }
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }
    }

    public partial class HororaPlayer {
        internal void BeginBedStrike()=>strikes.Begin(1,true);
        internal void SwingBedStrike(float remaining,AudioSource source=null)=>strikes.Swing(source??tour.cues,remaining);
        internal void BedImpact(Vector3 contact,Vector3 normal,AudioSource source=null){
            strikes.Impact(source??tour.cues,true);
            StrikeBurst(contact,normal,true);
        }
        internal void DrawBedImpact()=>DrawStrikeBursts();
    }
}
