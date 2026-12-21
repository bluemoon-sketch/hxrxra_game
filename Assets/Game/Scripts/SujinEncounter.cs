using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        AudioSource sobs;
        bool sujinActive;
        Texture2D sujinYelp;
        HororaTumble tumble;
        float tumbleTime;

        // Only the player's camera gets interference. Mirrors and inventory cameras
        // must never pick up the pass, even while the scream is on screen.
        sealed class SujinDistortion : ScriptableRenderPass {
            readonly Camera view;
            readonly Material fx;
            bool active;

            public SujinDistortion(Camera camera){
                view=camera;
                var shader=Resources.Load<Shader>("SujinDistortion");
                if(!shader||!shader.isSupported)return;
                fx=new Material(shader);
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture=true;
                RenderPipelineManager.beginCameraRendering+=Enqueue;
            }
            public void Set(float noise,float rush,float time,Vector3 eyes,float wave=0,float clearRadius=0){
                active=noise>0||rush>0;
                if(!active||!fx)return;
                var center=view.WorldToViewportPoint(eyes);
                fx.SetVector("_Focus",new Vector4(center.x,center.y,noise,rush));
                fx.SetFloat("_Tick",Mathf.Floor(time*32));
                fx.SetFloat("_Wave",wave);
                fx.SetFloat("_ClearRadius",clearRadius);
            }
            void Enqueue(ScriptableRenderContext context,Camera camera){
                if(active&&camera==view&&fx)camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame){
                var buffers=frame.Get<UniversalResourceData>();
                if(buffers.isActiveTargetBackBuffer)return;
                var src=buffers.activeColorTexture;
                var desc=graph.GetTextureDesc(src);
                desc.name="Sujin distortion";
                desc.clearBuffer=false;
                var dst=graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src,dst,fx,0),passName:desc.name);
                buffers.cameraColor=dst;
            }
            public void Release(){
                RenderPipelineManager.beginCameraRendering-=Enqueue;
                if(fx)Object.Destroy(fx);
            }
        }
        SujinDistortion sujinFx;
        void ReleaseSujinFx(){
            sujinFx?.Release();
            sujinFx=null;
        }

        static readonly Vector3 sujinSpot=new(-13.72f,.02f,6.53f);
        static readonly Vector3 sujinStand=new(-11.07f,.013f,7.72f);
        void LabelSujin(Transform actor,Transform chest){
            // Align the print with the raised badge on the uniform in the first hover pose.
            var canvas=new GameObject("김수진",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=player.view;
            var plate=(RectTransform)canvas.transform;
            plate.sizeDelta=new Vector2(264,94);
            plate.SetPositionAndRotation(actor.TransformPoint(-.094f,1.449f,.180f),
                actor.rotation*Quaternion.LookRotation(new Vector3(.43f,-.12f,-.90f)));
            plate.localScale=Vector3.one*.00045f;
            plate.SetParent(chest,true);
            T Print<T>(string label,float x,float width,float height,Color color) where T:Graphic{
                var graphic=new GameObject(label,typeof(RectTransform)).AddComponent<T>();
                graphic.rectTransform.SetParent(plate,false);
                graphic.rectTransform.anchoredPosition=new Vector2(x,0);
                graphic.rectTransform.sizeDelta=new Vector2(width,height);
                graphic.color=color;
                graphic.raycastTarget=false;
                return graphic;
            }
            var teal=new Color32(28,73,76,255);
            Print<Image>("Rim",0,264,94,teal);
            Print<Image>("Enamel",0,256,86,new Color32(204,215,207,255));
            Print<Image>("Cross",-100,40,13,teal);
            Print<Image>("Cross",-100,13,40,teal);
            var name=Print<Text>("Name",23,206,86,new Color32(12,24,29,255));
            name.font=opening.speaker.font;
            name.fontSize=64;
            name.fontStyle=FontStyle.Bold;
            name.alignment=TextAnchor.MiddleCenter;
            name.text="김수진";
        }
        bool CheckSujin(){
            if(!Entered||BlockInput)return false;
            var floor=floors[level].transform;
            var pos=floor.InverseTransformPoint(player.transform.position);
            bool inside=pos.x< -8.26f&&pos.x> -16&&pos.z>5&&pos.z<10;
            if(!inside||pawnLocation!=0){
                if(sobs){Destroy(sobs.gameObject);sobs=null;}
                if(inside)FindPawn(pos);
                return false;
            }
            if(!sobs){
                var ghost=Instantiate(Resources.Load<GameObject>("WashroomSujin"),floor,false);
                ghost.transform.localPosition=sujinSpot;
                ghost.transform.localRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sujinSpot-sujinStand,Vector3.up));
                var surface=ghost.GetComponentInChildren<SkinnedMeshRenderer>();
                var props=new MaterialPropertyBlock();
                surface.GetPropertyBlock(props);
                props.SetFloat("_FloorY",floor.position.y);
                surface.SetPropertyBlock(props);
                sobs=ghost.AddGameAudio();
                sobs.playOnAwake=false;
                sobs.clip=Resources.Load<AudioClip>("Foley/SujinSobs");
                sobs.loop=true;
                sobs.minDistance=3;
                sobs.spatialBlend=.58f;
                if(sobs.clip)sobs.Play();
            }
            // Past the end of the privacy partition, regardless of camera direction.
            if(pos.x> -10.38f||player.Busy)return false;
            StartCoroutine(SujinEncounter());
            return true;
        }

        float pawnReach,pawnBend,pawnLift;
        Vector3 pawnRest;
        Transform liftedChip;
        Quaternion? knightRestRotation;
        static readonly float[] knightCurl={.33f,.15f, .35f,.12f, .56f,.57f, .69f,.82f, .72f,.55f};
        void ReachForChip(float t,GameObject glow,float bend){
            pawnReach=Phase(t,.54f,1.31f);
            pawnBend=bend*Phase(t,.44f,1.25f)*(1-Phase(t,1.52f,2.35f));
            pawnLift=Phase(t,1.4f,2.34f);
            if(t>=1.19f&&glow.activeSelf)glow.SetActive(false);
        }
        void PosePawnPickup(){
            var body=player.transform;
            tumble.BendForChip(pawnBend,pawnReach);
            if(knightRestRotation.HasValue){
                PoseKnightGrip(knightRestRotation.Value);
                return;
            }
            var grip=Vector3.Lerp(pawnRest,body.TransformPoint(.12f,1.17f,.36f),pawnLift);
            var tilt=body.rotation*Quaternion.Euler(43-81*pawnLift,0,0);
            var palm=Quaternion.LookRotation(tilt*Vector3.forward,tilt*Vector3.left);
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var offset=tilt*new Vector3(.02f,.017f,-.115f);
            float arc=Mathf.Sin(Mathf.PI*pawnReach);
            PoseRightArm(Vector3.Lerp(hand.position,grip+offset,pawnReach)+Vector3.up*(.12f*arc),
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,pawnReach),
                body.TransformDirection(.85f,-.35f,-.7f));
            AlignRightWrist(arc,pawnReach);
            for(int i=0;i<player.gripJoints.Length;i++){
                var finger=player.gripJoints[i];
                finger.localRotation=Quaternion.Slerp(finger.localRotation,player.closedGrip[i],pawnReach*(i>=8?.61f:.25f));
            }
            if(pawnLift>0){
                var held=Vector3.Lerp(pawnRest,hand.position-offset,Phase(pawnLift,0,.12f));
                liftedChip.SetPositionAndRotation(held,body.rotation*Quaternion.Euler(-90-61*pawnLift,0,0));
            }
        }

        void PoseKnightGrip(Quaternion rest){
            var body=player.transform;
            // Fit the 6 mm disc between the thumb pad and the index and middle fingers.
            // Palm space points along the fingers, with up towards the index finger.
            var center=new Vector3(-.0316f,.034f,.0917f);
            var gripFrame=Quaternion.LookRotation(new Vector3(1,.035f,.47f),Vector3.up);
            var start=Quaternion.LookRotation(-(rest*Vector3.forward),body.up)
                     *Quaternion.Euler(0,0,31)*Quaternion.Inverse(gripFrame);
            var finish=body.rotation*Quaternion.LookRotation(new Vector3(-.19f,.26f,.95f),new Vector3(.18f,.95f,-.17f));
            var palm=Quaternion.Slerp(start,finish,pawnLift);
            var basis=Quaternion.LookRotation((index.position+little.position)*.5f-hand.position,index.position-little.position);
            var target=Vector3.Lerp(pawnRest,body.TransformPoint(.12f,1.17f,.36f),pawnLift);
            float arc=Mathf.Sin(Mathf.PI*pawnReach);
            var pole=Vector3.ProjectOnPlane(elbow.position-arm.position,hand.position-arm.position).normalized;
            var bend=Vector3.Lerp(new Vector3(1,.28f,-.15f),new Vector3(.75f,-.55f,-.65f),pawnLift);
            PoseRightArm(Vector3.Lerp(hand.position,target-palm*center,pawnReach)+body.up*(.1f*arc),
                Quaternion.Slerp(hand.rotation,palm*Quaternion.Inverse(basis)*hand.rotation,pawnReach),
                Vector3.Slerp(pole,body.TransformDirection(bend),Phase(pawnReach,0,.8f)));
            AlignRightWrist(arc,pawnReach);
            float close=Phase(pawnReach,.72f,1);
            for(int i=0;i<knightCurl.Length;i++){
                var finger=player.gripJoints[i];
                float curl=knightCurl[i]*(i<4||i>=8?Mathf.Lerp(.48f,1,close):1);
                var pose=Quaternion.Slerp(Quaternion.identity,player.closedGrip[i],curl);
                finger.localRotation=Quaternion.Slerp(finger.localRotation,pose,pawnReach);
            }
            // Keep the original print orientation at contact and carry it with the palm.
            if(pawnLift>0)liftedChip.SetPositionAndRotation(hand.position+palm*center,palm*Quaternion.Inverse(start)*rest);
            else liftedChip.position=pawnRest;
        }

        IEnumerator SujinEncounter(){
            InSequence=true;
            var view=player.view;
            var cam=view.transform;
            var actor=sobs.transform;
            var body=player.transform;
            var beam=player.flashlight;
            float wide=view.fieldOfView,brightness=beam.intensity;
            var start=body.position;
            var startRotation=body.rotation;
            var floor=floors[level].transform;
            var stand=floor.TransformPoint(sujinStand);
            var spot=actor.position;
            var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(spot-stand,Vector3.up));
            var toPlayer=facing*Vector3.back;
            Vector3 Point(float x,float y,float z)=>floor.TransformPoint(x,y,z);
            float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            void Shot(Vector3 eye,Vector3 look,float fov,float tilt=0){
                cam.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye)*Quaternion.Euler(0,0,tilt));
                view.fieldOfView=fov;
            }
            void Sound(string clip){
                var audio=Resources.Load<AudioClip>("Foley/"+clip);
                if(audio)cues.PlayOneShot(audio);
            }
            try{
                player.SetCrouch(false);
                sujinActive=true;
                player.ShowEquipment(true);
                player.SetPlayerVisible(true);
                var eye=Point(-10.32f,1.51f,7.11f);
                var focus=Point(-13.72f,1.27f,7.33f);
                var stride=Vector3.ProjectOnPlane(stand-start,Vector3.up);
                var walk=stride.sqrMagnitude>.001f?Quaternion.LookRotation(stride):facing;
                float duration=Mathf.Clamp(Vector3.Distance(stand,start)/1.47f,.48f,1.65f);
                player.UpdateGait(Vector3.Distance(stand,start)/duration,false);
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=t/duration;
                    body.position=Vector3.Lerp(start,stand,u);
                    body.rotation=Quaternion.Slerp(Quaternion.Slerp(startRotation,walk,Ease(u,0,.3f)),facing,Ease(u,.52f,1));
                    Shot(eye,focus,65-11*Ease(u,0,1));
                    beam.transform.SetPositionAndRotation(body.position+Vector3.up*1.21f,facing);
                    yield return null;
                }
                player.Teleport(stand);
                player.yaw=facing.eulerAngles.y;
                body.rotation=facing;
                player.Animate("Idle",.12f);
                opening.Begin(player,ArrivalDialogue.Scene.Sujin);
                for(float t=0;opening.Active;t+=Time.deltaTime){
                    float push=Ease(t,0,5);
                    Shot(eye+Vector3.left*(.06f*push),focus,54-3*push);
                    yield return null;
                }

                // Freeze the hover so the shoulders stay still through the first head turn.
                var anim=actor.GetComponent<Animation>();
                anim.Stop();
                anim.clip.SampleAnimation(actor.gameObject,0);
                beam.intensity=brightness*.33f;
                var bones=actor.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>bones.First(b=>b.name==name);
                var skull=Bone("Head");
                LabelSujin(actor,Bone("UpperChest"));
                var headRest=Quaternion.Inverse(actor.rotation)*skull.rotation;
                var left=Bone("LeftEye");
                var right=Bone("RightEye");
                var shoulders=new[]{Bone("LeftUpperArm"),Bone("RightUpperArm")};
                var wrists=new[]{Bone("LeftHand"),Bone("RightHand")};
                var rest=shoulders.Select(b=>b.localRotation).ToArray();
                Vector3 Eyes()=>(left.position+right.position)*.5f;
                void Twist(float angle,float tilt){
                    // Pivot at the top of the neck. The collar stays in the sampled pose.
                    skull.rotation=Quaternion.AngleAxis(tilt,toPlayer)*Quaternion.AngleAxis(angle,Vector3.up)*actor.rotation*headRest;
                }
                player.SetPlayerVisible(false);
                sujinFx=new SujinDistortion(view);
                var surface=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var props=new MaterialPropertyBlock();
                surface.GetPropertyBlock(props);
                void Smile(float amount){
                    props.SetFloat("_Smile",amount);
                    surface.SetPropertyBlock(props);
                }
                const float turnEnd=1.48f, smileStart=turnEnd+.50f, smileEnd=smileStart+1f;
                const float firstSmile=.56f;
                bool snapped=false;
                for(float t=0;t<smileEnd+.24f;t+=Time.deltaTime){
                    float push=Ease(t,0,1.89f);
                    sobs.volume=1-Ease(t,0,.36f);
                    if(!snapped&&t>=1.05f){snapped=true;Sound("SujinNeck");}
                    float turn=61*Ease(t,.34f,.96f)+130*Ease(t,1.05f,1.26f)-6*Ease(t,1.26f,turnEnd);
                    Twist(turn,14*Ease(t,1.36f,1.93f));
                    if(t>=smileStart)Smile(firstSmile*Ease(t,smileStart,smileEnd));
                    Shot(spot+toPlayer*(1.7f-.54f*push)+Vector3.up*1.58f,
                        skull.position+Vector3.up*Mathf.Lerp(-.11f,.055f,push),39-9*push,-3*push);
                    float crackle=.36f*Ease(t,.67f,.72f)*(1-Ease(t,.73f,.81f))
                        +Ease(t,1.02f,1.08f)*(1-Ease(t,1.24f,1.39f))
                        +.48f*Ease(t,1.42f,1.45f)*(1-Ease(t,1.46f,1.54f));
                    sujinFx.Set(crackle,0,t,skull.position+Vector3.up*.055f,clearRadius:.33f);
                    yield return null;
                }
                sujinFx.Set(0,0,0,default);
                sobs.Stop();
                // Reuse the paused-with-menu source for Horora's non-spatial heartbeat.
                sobs.loop=false;
                sobs.spatialBlend=0;
                sobs.volume=1;
                sobs.Route(SoundBus.BGM);
                sobs.clip=Resources.Load<AudioClip>("Foley/SujinPulse");
                var snapRight=Resources.Load<AudioClip>("Foley/SujinSnapRight");
                var snapLeft=Resources.Load<AudioClip>("Foley/SujinSnapLeft");
                var lunge=Resources.Load<AudioClip>("Foley/SujinLunge");
                sujinYelp=Resources.Load<Texture2D>("HororaArarak");
                player.SetPlayerVisible(true);
                for(float t=0;t<.84f;t+=Time.deltaTime){
                    flinch=Ease(t,0,.115f)*(1-.62f*Ease(t,.26f,.84f));
                    yelpScale=Ease(t,0,.08f)*(1+.15f*Mathf.Sin(Mathf.PI*Ease(t,0,.2f)))*(1-Ease(t,.70f,.84f));
                    Shot(Point(-10.27f,1.38f,6.98f),Point(-12.52f,1.29f,7.64f),62+4*flinch);
                    yield return null;
                }

                yelpScale=flinch=0;
                player.SetPlayerVisible(false);
                var lens=spot+toPlayer*2.53f+Vector3.up*1.43f;
                var fullBody=spot+Vector3.up*1.03f;
                // Overlap the heartbeat with the torso turn so the first step comes
                // sooner without cutting the pulse short or speeding up the gait.
                const float turnDuration=.93f, overlap=.75f;
                float elapsed=overlap-turnDuration;
                bool pulseStarted=false;
                for(;elapsed<overlap;elapsed+=Time.deltaTime){
                    float t=elapsed+turnDuration-overlap;
                    if(!pulseStarted && elapsed>=0){
                        pulseStarted=true;
                        if(sobs.clip)sobs.Play();
                    }
                    float turn=45*Ease(t,.04f,.35f)+135*Ease(t,.33f,.70f);
                    actor.rotation=Quaternion.AngleAxis(turn,Vector3.up)*facing;
                    Twist(185-turn,14-11*Ease(t,.43f,.83f));
                    Shot(lens,fullBody,48+5*Ease(t,.16f,.77f));
                    yield return null;
                }
                actor.rotation=Quaternion.LookRotation(toPlayer);

                var elbow=Bone("RightLowerArm");
                var fingers=Bone("RightMiddleProximal");
                var elbowRest=elbow.localRotation;
                var wristRest=wrists[1].localRotation;
                var side=actor.right;
                void Aim(Transform joint,Transform end,Vector3 direction,float weight){
                    var swing=Quaternion.FromToRotation(end.position-joint.position,direction);
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,swing,weight)*joint.rotation;
                }
                var thighs=new[]{Bone("LeftUpperLeg"),Bone("RightUpperLeg")};
                var knees=new[]{Bone("LeftLowerLeg"),Bone("RightLowerLeg")};
                var feet=new[]{Bone("LeftFoot"),Bone("RightFoot")};
                var anchors=feet.Select(b=>b.position).ToArray();
                var footRest=feet.Select(b=>b.rotation).ToArray();
                // Pin the supporting ankle in world space as the hips travel forward.
                void Plant(int i,Vector3 target,float roll){
                    var hip=thighs[i];
                    var knee=knees[i];
                    var foot=feet[i];
                    float a=Vector3.Distance(hip.position,knee.position);
                    float b=Vector3.Distance(knee.position,foot.position);
                    var line=target-hip.position;
                    float length=Mathf.Min(line.magnitude,a+b-.0001f);
                    var axis=line.normalized;
                    float along=(a*a-b*b+length*length)/(2*length);
                    var pole=Vector3.ProjectOnPlane(toPlayer+side*(i==0?-.13f:.13f),axis).normalized;
                    var bend=axis*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                    Aim(hip,knee,bend,1);
                    Aim(knee,foot,target-knee.position,1);
                    foot.rotation=Quaternion.AngleAxis(roll,side)*footRest[i];
                }
                // Keep the hips travelling through the second stride. The lunge
                // takes over before the trailing foot can come to rest.
                const float attackAt=5.48f;
                Vector3 Walk(float t){
                    float start=Mathf.Clamp01((t-2.86f)/.64f);
                    float travel=.24f*(.32f*start*start+Mathf.Max(0,t-3.5f));
                    float lean=Ease(t,2.68f,3.22f)-2*Ease(t,3.45f,4.21f)+Ease(t,4.8f,attackAt);
                    return spot+toPlayer*travel+side*(.034f*lean)
                        -Vector3.up*(.044f*Ease(t,3.43f,4.18f)+.029f*Ease(t,4.98f,attackAt));
                }
                var launch=Walk(attackAt);
                var closeLens=launch+toPlayer*1.5f+Vector3.up*1.54f;
                var stare=launch+Vector3.up*1.48f;
                // Counter the roll baked into the hover pose so both eyes level out on the snap.
                Twist(5,0);
                var across=right.position-left.position;
                if(Vector3.Dot(across,side)<0)across=-across;
                float levelRoll=-Mathf.Atan2(across.y,Vector3.Dot(across,side))*Mathf.Rad2Deg;
                const float snapAt=overlap+.26f, peak=snapAt+.14f, straighten=2.92f;
                const float raiseAt=overlap+.35f, reverseAt=3.72f, reversePeak=reverseAt+.14f;
                bool rightPlayed=false,leftPlayed=false;
                for(;elapsed<attackAt;elapsed+=Time.deltaTime){
                    float t=elapsed;
                    // Each clip has a short lead-in before the crack at mid-swing.
                    if(!rightPlayed && t>=snapAt){
                        rightPlayed=true;
                        if(snapRight)cues.PlayOneShot(snapRight);
                    }
                    if(!leftPlayed && t>=reverseAt){
                        leftPlayed=true;
                        if(snapLeft)cues.PlayOneShot(snapLeft);
                    }
                    // Snap past the resting tilt, recoil once, then hold the stare.
                    float cant=Mathf.Lerp(3,levelRoll+38,Ease(t,snapAt,peak));
                    cant-=11*Ease(t,peak,peak+.19f);
                    // Keep a slight tilt through the first step, then whip across before footfall.
                    cant=Mathf.Lerp(cant,levelRoll+9,Ease(t,straighten,straighten+.34f));
                    cant=Mathf.Lerp(cant,levelRoll-37,Ease(t,reverseAt,reversePeak));
                    cant+=11*Ease(t,reversePeak,reversePeak+.18f);
                    cant=Mathf.Lerp(cant,levelRoll,Ease(t,4.76f,attackAt));
                    Smile(Mathf.Lerp(firstSmile,1f,Ease(t,straighten,4.82f)));
                    float step=Ease(t,3.05f,4.04f),lift=Mathf.Sin(Mathf.PI*step);
                    actor.position=Walk(t);
                    // Unroll the toe-down hover pose into a flat step without driving
                    // the knee through the hem of the uniform.
                    float heel=Ease(t,3.18f,4.04f);
                    Plant(0,anchors[0]+toPlayer*(.49f*step)+Vector3.up*(.023f*lift-.081f*heel),-12*lift-28*heel);
                    float next=Ease(t,4.07f,5.59f),swing=Mathf.Sin(Mathf.PI*next);
                    Plant(1,anchors[1]+toPlayer*(.64f*next)+Vector3.up*(.046f*swing-.052f*next),-16*next-8*swing);
                    // Leave the left arm hanging until the lunge.
                    shoulders[1].localRotation=rest[1];
                    elbow.localRotation=elbowRest;
                    wrists[1].localRotation=wristRest;
                    float reach=Ease(t,raiseAt,raiseAt+.47f);
                    float extend=Ease(t,raiseAt+.40f,straighten+.35f);
                    float curl=Ease(t,raiseAt+.16f,raiseAt+.72f);
                    Aim(shoulders[1],elbow,toPlayer+side*.4f-Vector3.up*.56f,.70f*reach+.30f*extend);
                    Aim(elbow,wrists[1],toPlayer-side*.28f+Vector3.up*.63f,.86f*reach+.14f*extend);
                    Aim(wrists[1],fingers,toPlayer-side*.19f-Vector3.up*.34f,curl);
                    Twist(5,cant);
                    float push=Ease(t,4.15f,attackAt);
                    Shot(Vector3.Lerp(lens,closeLens,push),Vector3.Lerp(fullBody,stare,push),53-10*push);
                    // Faster bursts as she closes in. Keep the eyes clear until the rush.
                    float approach=t/attackAt;
                    float beat=Mathf.Repeat(t*(1.10f+.38f*approach),1);
                    float burst=Ease(beat,.035f,.09f)*(1-Ease(beat,.23f,.32f));
                    float echo=Ease(beat,.37f,.41f)*(1-Ease(beat,.44f,.51f));
                    float noise=(.57f+.4f*approach)*(burst+.46f*echo);
                    sujinFx.Set(noise,0,t,Eyes());
                    yield return null;
                }
                var raised=shoulders[1].localRotation;
                var bent=elbow.localRotation;
                var hanging=wrists[1].localRotation;
                sobs.Stop();
                // The ghost vanishes mid-scream, so keep the orchestral hit and voice on the player.
                props.SetFloat("_Smile",0);
                props.SetFloat("_Scream",1);
                surface.SetPropertyBlock(props);
                if(lunge)cues.PlayOneShot(lunge);
                else Sound("SujinScream");
                // Cut her out at peak shake, before the face settles into focus.
                const float vanish=.214f;
                for(float t=elapsed-attackAt;t<.52f;t+=Time.deltaTime){
                    float rush=Ease(t,0,.245f),hit=Ease(t,.095f,.19f);
                    if(t>=vanish&&actor.gameObject.activeSelf)actor.gameObject.SetActive(false);
                    Twist(5,levelRoll-6*rush);
                    actor.position=launch+toPlayer*(1.07f*rush+.24f*t*(1-rush))+Vector3.up*(.086f*Mathf.Sin(rush*Mathf.PI)-.185f*rush);
                    elbow.localRotation=Quaternion.Slerp(bent,elbowRest,rush);
                    wrists[1].localRotation=Quaternion.Slerp(hanging,wristRest,rush);
                    for(int i=0;i<2;i++){
                        var upper=shoulders[i];
                        upper.localRotation=i==1?raised:rest[i];
                        var reach=toPlayer+Vector3.up*.23f+actor.right*(i==0?-.28f:.28f);
                        Aim(upper,wrists[i],reach,Ease(t,0,.21f));
                    }
                    float shake=(.18f*rush+.82f*hit)*Mathf.Exp(-10*Mathf.Max(0,t-.25f));
                    var offset=new Vector3(Mathf.Sin(78*t),Mathf.Sin(101*t),Mathf.Cos(51*t))*(.036f*shake);
                    Shot(closeLens+offset,Vector3.Lerp(stare,Eyes()-Vector3.up*.026f,Ease(t,0,.155f)),
                        43+18*rush,shake*9*Mathf.Sin(73*t));
                    cam.rotation*=Quaternion.Euler(3.3f*Mathf.Sin(54*t)*shake,2.6f*Mathf.Cos(67*t)*shake,0);
                    sujinFx.Set(0,Ease(t,0,.14f)*(1-Ease(t,.24f,.46f)),t,Eyes());
                    yield return null;
                }
                ReleaseSujinFx();
                player.SetPlayerVisible(true);
                tumble=new HororaTumble(player,holdingTool:player.Tool!=0);
                bool landed=false;
                for(float t=0;t<3.17f;t+=Time.deltaTime){
                    tumbleTime=t;
                    if(!landed&&t>=.44f){landed=true;Sound("HororaTumble");}
                    float jolt=Mathf.Exp(-10*Mathf.Max(0,t-.44f))*Mathf.Sin(61*Mathf.Max(0,t-.44f));
                    float low=Ease(t,.02f,.55f)*(1-Ease(t,1.86f,2.99f));
                    var at=stand+Vector3.up*(.86f-.45f*low)+toPlayer*(.29f*low);
                    Shot(Point(-10.51f,1.61f-.26f*low+.044f*jolt,9.68f),at,54-8*low,4*low+3*jolt);
                    beam.intensity=brightness*(.7f-.46f*low);
                    beam.transform.position=cam.position;
                    beam.transform.LookAt(at);
                    yield return null;
                }
                badgeBeforeSujin=HasStaffBadge;
                RestorePawn(level+1);
                var drop=pawnDrop.transform.position;
                beam.intensity=brightness*.31f;
                for(float t=0;t<.88f;t+=Time.deltaTime){
                    Shot(drop+new Vector3(.41f,.39f+.18f*t,-.17f),drop,38+7*t);
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    yield return null;
                }
                // Free her right hand and take one step so the disc is just ahead of her right shoe.
                sujinActive=false;
                player.ShowEquipment(false);
                pawnRest=drop;
                liftedChip=pawnDrop.transform;
                var pickupFacing=Quaternion.LookRotation(Vector3.ProjectOnPlane(drop-stand,Vector3.up))*Quaternion.Euler(0,-20,0);
                var pickup=drop-pickupFacing*new Vector3(.16f,0,.415f);
                pickup.y=stand.y;
                player.Animate("Walk",.1f);
                var eyePickup=Point(-11.22f,1.26f,5.46f);
                bool planted=false;
                for(float t=0;t<2.54f;t+=Time.deltaTime){
                    float step=Phase(t,0,.62f);
                    body.SetPositionAndRotation(Vector3.Lerp(stand,pickup,step),Quaternion.Slerp(facing,pickupFacing,step));
                    if(!planted&&t>=.55f){planted=true;player.Animate("Idle",.14f);}
                    ReachForChip(t,pawnGlow,1);
                    var at=Vector3.Lerp(body.position+Vector3.up*.84f,drop+Vector3.up*.45f,pawnBend);
                    var pickupLens=eyePickup-Vector3.up*(.34f*pawnBend);
                    Shot(pickupLens,at+Vector3.up*(pawnLift*.23f),53-10*pawnBend-8*pawnLift);
                    beam.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    yield return null;
                }
                stand=pickup;
                facing=pickupFacing;
            }finally{
                pawnReach=pawnBend=pawnLift=0;
                liftedChip=null;
                sujinActive=false;
                ReleaseSujinFx();
                tumble=null;
                sujinYelp=null;
                yelpScale=flinch=0;
                if(sobs)Destroy(sobs.gameObject);
                sobs=null;
                player.Teleport(stand);
                player.yaw=facing.eulerAngles.y;
                player.pitch=18;
                body.rotation=facing;
                player.ShowEquipment(true);
                beam.intensity=brightness;
                beam.enabled=player.lightOn;
                view.fieldOfView=wide;
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
            InspectPawnPickup();
        }
    }
}
