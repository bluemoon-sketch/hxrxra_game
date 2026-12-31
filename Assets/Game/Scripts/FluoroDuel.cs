using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // A separate instance keeps the scripted spider out of the combat roster.
        sealed class FilmSpider : System.IDisposable {
            internal readonly Animation motion;
            internal readonly Transform root,head,left,right,scythe,foreleg;
            readonly SkinnedMeshRenderer skin;
            readonly Mesh mask;
            readonly Material lining;
            internal float gape,ocelli,roll,sweep,snap,stare;
            internal Vector3 gaze;
            internal FilmSpider(Transform room){
                var go=Instantiate(Resources.Load<UpperWardRoster>("UpperWardRoster").spider,room,false);
                go.name="Film room - patient";
                root=go.transform;
                motion=go.GetComponent<Animation>();
                motion.cullingType=AnimationCullingType.AlwaysAnimate;
                skin=go.GetComponent<SkinnedMeshRenderer>();
                skin.updateWhenOffscreen=true;
                Transform Bone(string name)=>System.Array.Find(skin.bones,b=>b.name==name);
                head=Bone("Head");
                left=Bone("ArmLTip");
                right=Bone("ArmRTip");
                scythe=Bone("LegR0Tip");
                foreleg=Bone("LegL0Tip");
                mask=FilmSpiderMouth.Build(skin.sharedMesh,System.Array.IndexOf(skin.bones,head));
                if(mask){
                    skin.sharedMesh=mask;
                    lining=new Material(Resources.Load<Shader>("FilmMouth"));
                    lining.SetTexture("_Patient",skin.sharedMaterial.GetTexture("_BaseMap"));
                    lining.SetTexture("_Face",Resources.Load<Texture2D>("Film-B-eyes"));
                    lining.SetTexture("_Fangs",Resources.Load<Texture2D>("Film-A-fangs"));
                    skin.sharedMaterials=new[]{skin.sharedMaterial,lining};
                }
            }
            Material dust;
            PatientParticles plume;
            float impactTime;
            internal float stamp,clawHeight,withdraw,thrust,extension;
            float load,lash,lag;
            // Chamber the elbows first. The wrists fold on the way up and
            // unfurl just before the claws strike the bar or the tiles.
            internal void Overhead(float wind,float fall,float flick){
                load=wind*(1-fall);
                lash=4*fall*(1-fall);
                lag=wind*(1-flick);
            }
            internal void ThrowDust(Vector3 hit){
                // CastRush's floor puffs are world-space. Leave them behind as the spider runs.
                dust=new Material(Resources.Load<Shader>("CastRush"));
                const int count=48;
                var marks=new Vector4[count];
                for(int i=0;i<count;i++){
                    float angle=i*2.4f;
                    // Stagger a second wave along the path of the flying tiles.
                    float wave=Max(0,i-25)/22f;
                    var p=hit+new Vector3(.50f*Sin(angle)-1.82f*wave-.18f,.055f,.47f*Cos(angle));
                    marks[i]=new Vector4(p.x,p.y,p.z,-1-.003f*(i%10)-.28f*wave);
                }
                dust.SetVectorArray("_Marks",marks);
                dust.SetVector("_Forward",Vector3.left);
                dust.SetVector("_Origin",hit);
                impactTime=Time.time;
                const int quads=48*5+24+8*count;
                plume=new PatientParticles(root.parent,dust,quads);
                plume.Draw(quads,hit);
            }
            void PlantClaw(Transform tip,float side){
                var mid=tip.parent;
                var arm=mid.parent;
                var upper=arm.localRotation;
                var lower=mid.localRotation;
                var wrist=tip.localRotation;
                float fold=Max(withdraw,load);
                var forward=Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;
                var target=root.position+forward*(1.06f-.29f*load+.32f*lash)
                    +root.right*((.33f+.10f*load+.08f*lash)*side);
                target.y=clawHeight+side*.075f*load+.09f*lag;
                // The body pitches during the hop. Keep the recoiling hands
                // in front of the shoulders, clear of the upper legs behind them.
                var guard=arm.position+forward*.42f+root.right*(side*.23f)+Vector3.up*(.11f+side*.085f);
                target=Vector3.Lerp(target,guard,withdraw);
                // Bring the pole behind the rising wrist so the elbows bow out
                // instead of straightening both arms throughout the lift.
                var pole=root.right*side+Vector3.up*(.48f-1.27f*fold)-root.forward*(.35f*fold);
                // Reserve enough reach to unfold into the strike, even when
                // the torso dips below the authored world-space claw height.
                float length=Vector3.Distance(arm.position,mid.position)+Vector3.Distance(mid.position,tip.position);
                target=arm.position+Vector3.ClampMagnitude(target-arm.position,length*(.986f-.29f*fold));
                SolveArm(arm,mid,tip,target,tip.rotation,pole);
                arm.localRotation=Quaternion.Slerp(upper,arm.localRotation,stamp);
                mid.localRotation=Quaternion.Slerp(lower,mid.localRotation,stamp);
                var curl=Quaternion.Euler(19+39*lag-31*lash,side*(9-21*fold),-side*(13+15*fold));
                tip.localRotation=Quaternion.Slerp(wrist,curl,stamp);
            }
            internal void Pose(){
                if(dust){
                    float age=Time.time-impactTime;
                    if(age<1.46f)dust.SetVector("_Timing",new Vector4(age,age,impactTime,0));
                    else plume.Hide();
                }
                if(stamp>0){
                    var chest=left.parent.parent.parent;
                    chest.localRotation*=Quaternion.Euler(-9*load+8*lash,7*load-5*lash,-6*load);
                    PlantClaw(left,-1);
                    PlantClaw(right,1);
                }
                // Lead with the neck, then cant the face against the twist of the thorax.
                var neck=head.parent;
                neck.rotation=Quaternion.AngleAxis(roll*.36f,root.forward)*neck.rotation;
                head.rotation=Quaternion.AngleAxis(roll*.64f,root.forward)*head.rotation;
                if(snap>0){
                    neck.rotation=Quaternion.AngleAxis(19*snap,root.right)*neck.rotation;
                    head.rotation=Quaternion.AngleAxis(-24*snap,root.right)*head.rotation;
                }
                if(stare>0){
                    var direction=Quaternion.LookRotation(gaze-head.position,root.up);
                    var target=direction*Quaternion.Euler(-6-4*snap,-8*snap,roll)*Quaternion.Inverse(NeuroSpiderScare.faceFrame);
                    head.rotation=Quaternion.Slerp(head.rotation,target,stare);
                }
                if(mask){
                    skin.SetBlendShapeWeight(0,Clamp01(gape)*100);
                    lining.SetFloat("_Open",ocelli);
                    lining.SetFloat("_Light",.60f+.78f*Clamp01(snap*1.3f));
                }
                if(thrust>0){
                    var mid=foreleg.parent;
                    var spike=root.TransformPoint(-.98f+.83f*extension,1.71f-.18f*extension,.49f+1.28f*extension);
                    SolveArm(mid.parent,mid,foreleg,Vector3.Lerp(foreleg.position,spike,thrust),foreleg.rotation,
                        root.up-root.right*.82f);
                }
                if(sweep>0){
                    // The long front leg sweeps across at head height, curling back under the body.
                    float reach=Sin(PI*sweep);
                    var target=root.TransformPoint(1.16f*Cos(PI*sweep),1.42f+.15f*Sin(2*PI*sweep),.82f+.67f*reach);
                    var mid=scythe.parent;
                    var weight=EaseFilm(sweep*4)*(1-EaseFilm((sweep-.73f)/.27f));
                    SolveArm(mid.parent,mid,scythe,Vector3.Lerp(scythe.position,target,weight),scythe.rotation,
                        root.up+root.right*.56f);
                }
            }
            public void Dispose(){
                Destroy(root.gameObject);
                plume?.Release();
                if(dust)Destroy(dust);
                Destroy(mask);
                Destroy(lining);
            }
        }

        FilmSpider filmRig;
        WindowStance filmStance;
        float filmGuard,filmRecoil,clawContact,filmDuck,filmSwing,filmEvade,filmHook,hookPhase,filmPry;
        static readonly Vector3 filmLanding=new(-11.46f,.026f,18.61f);
        IEnumerator FilmAmbush(SilkLayer strands){
            var eye=new Vector3(-14.21f,1.26f,18.82f);
            var hole=new Vector3(-12.25f,3.62f,19.25f);
            var light=player.flashlight;
            var cam=player.view;
            var prior=cam.transform.position;
            var start=cam.transform.rotation;
            float lens=cam.fieldOfView;
            var upView=Quaternion.LookRotation(hole-eye);
            player.SetPlayerVisible(false);
            using var rig=new FilmSpider(fluoroscopy.transform);
            rig.root.gameObject.SetActive(false);

            // Preload the spider and debris so the sound and first plunge share one clock.
            const float lead=.70f,plungeAt=.12f,secondDrop=1.21f,cutAt=1.53f;
            const float duration=lead+cutAt-plungeAt;
            const int quads=48*5+192;
            var dust=new Material(Resources.Load<Shader>("CastRush"));
            var chips=new PatientParticles(fluoroscopy.transform,dust,quads);
            var origin=hole-Vector3.up*.09f;
            dust.SetVector("_Origin",origin);
            dust.SetVector("_Forward",Vector3.right);
            try{
                chips.Draw(quads,origin);
                var face=Quaternion.LookRotation(Vector3.left);
                bool hiss=false,drop=false;
                FilmSound("Foley/FilmCeilingQuake",.49f);
                yield return Shot(duration,u=>{
                    float elapsed=duration*u;
                    dust.SetVector("_Timing",new Vector4(elapsed,elapsed,0,origin.y-.04f));
                    float rumble=EaseFilm(elapsed/.06f)*(1-EaseFilm((elapsed-.61f)/.39f));
                    float shake=rumble*(.52f+.16f*Sin(31*elapsed)+.12f*Cos(47*elapsed));
                    if(elapsed<lead){
                        float v=EaseFilm((elapsed-.035f)/.59f);
                        var rise=Vector3.Lerp(prior,eye,v)+Vector3.up*(.017f*Sin(49*elapsed)*rumble);
                        light.intensity=Lerp(4.7f,1.28f,v);
                        FilmShot(rise,rise+Quaternion.Slerp(start,upView,v)*Vector3.forward,Lerp(lens,47,v),shake);
                        return;
                    }
                    if(filmRig==null){
                        filmRig=rig;
                        rig.root.gameObject.SetActive(true);
                        FilmMotion(rig.motion,"Idle",2.4f);
                    }
                    float t=plungeAt+(elapsed-lead);
                    float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                    // The silk catches her weight once. Keep the flip entirely on the cut.
                    float plunge=E(plungeAt,.50f),tug=Sin(PI*E(.43f,.68f));
                    float fall=Pow(InverseLerp(secondDrop,cutAt,t),2);
                    float rattle=Sin(34*t)*E(.46f,.59f)*(1-E(.79f,1.13f));
                    float reveal=E(.36f,.68f)*(1-E(1.11f,1.48f));
                    rig.gape=E(.47f,.73f)*(1-E(1.08f,1.38f));
                    rig.roll=48*E(.21f,.54f)-74*E(.79f,.90f)+26*E(1.13f,cutAt)+4*rattle;
                    var pivot=hole+Vector3.Lerp(new(.10f,.92f,0),new(.28f,-.99f,-.24f),plunge);
                    pivot+=new Vector3(0,-.095f*tug,.06f*Sin(5*t)*(1-fall));
                    pivot=Vector3.Lerp(pivot,filmLanding+Vector3.up*1.32f,fall);
                    var pose=face*Quaternion.Euler(0,7*rattle,179+5*Sin(4*t));
                    rig.root.SetPositionAndRotation(pivot-pose*Vector3.up*.85f,pose);
                    strands.Begin();
                    for(int j=-1;j<=1;j++){
                        var d=Vector3.forward*j;
                        strands.Line(hole+d*.17f,pivot+d*.032f,.009f,new Color(.75f,.86f,.94f,.85f*(1-fall)));
                    }
                    strands.Submit();
                    if(!hiss&&t>=.54f){hiss=true;FilmSound("WardAudio/SpiderAlert",.37f);}
                    if(!drop&&t>=secondDrop){drop=true;FilmSound("WardAudio/SpiderDrop",.52f);}
                    var focus=Vector3.Lerp(hole,pivot+pose*new Vector3(0,.52f,.47f),E(.13f,.52f));
                    var at=eye+new Vector3(.22f,.35f,.21f)*reveal;
                    rig.gaze=at;
                    rig.stare=E(.13f,.42f)*(1-E(1.16f,cutAt));
                    light.intensity=1.28f+5.8f*E(.27f,.55f)+2*fall+.7f*rattle;
                    FilmShot(at,focus,47-12*reveal+6*fall,shake+.68f*tug+.29f*rattle);
                });
                chips.Hide();
                strands.Begin();
                strands.Submit();
                rig.roll=-33;
                rig.root.SetPositionAndRotation(filmLanding,face);
                yield return FilmDuel(rig.motion);
            }finally{
                chips.Release();
                Destroy(dust);
                filmRig=null;
            }
        }
        void PoseFilmFight(){
            filmRig.Pose();
            if(filmStance==null)return;
            if(filmDuck>0){
                var root=player.transform;
                if(player.InMidnightTrack)filmStance.Shift(.025f*filmDuck,.255f*filmDuck,-.21f*filmDuck,filmDuck);
                else if(player.UsesLegFit)filmStance.Shift(.04f*filmDuck,.27f*filmDuck,-.15f*filmDuck,filmDuck);
                else filmStance.Shift(.11f*filmDuck,.31f*filmDuck,-.09f*filmDuck);
                chest.rotation=Quaternion.AngleAxis((player.UsesLegFit?35:49)*filmDuck,root.right)*Quaternion.AngleAxis(-26*filmDuck,root.up)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(-26*filmDuck,root.right)*head.rotation;
                // Start the hook outside the knee, keeping the bar beside the
                // leg until the forward reach takes over.
                if(player.InLayeredSleeves){
                    var ready=player.UsesLegFit?root.TransformPoint(.41f,.61f,.14f):root.TransformPoint(.46f,.565f,.145f);
                    PoseRightArm(Vector3.Lerp(hand.position,ready,filmDuck),hand.rotation,root.TransformDirection(1,-1,-.42f));
                    DirectBar(new(.025f,.18f,1),filmDuck);
                }
            }
            if(filmHook>0){
                var root=player.transform;
                float w=filmHook,phase=hookPhase;
                chest.rotation=Quaternion.AngleAxis((-24+57*phase)*w,root.up)*chest.rotation;
                var wrist=root.TransformPoint(.36f-.48f*phase,.70f+.76f*phase,.39f+.15f*Sin(PI*phase));
                var target=Vector3.Lerp(hand.position,wrist,w);
                // Bring the bar around the ribs on recovery without moving either endpoint.
                if(player.UsesLegFit&&phase>=1)
                    target+=root.TransformDirection(.115f,0,.08f)*(4*w*(1-w));
                PoseRightArm(target,hand.rotation,root.TransformDirection(1,-1,-.32f));
                DirectBar(new Vector3(-.23f,-.71f+1.58f*phase,1),w);
            }else if(filmDuck>0){
                if(!player.InLayeredSleeves)DirectBar(new(-.36f,.18f,1),filmDuck);
            }
            else if(filmGuard>0){
                var root=player.transform;
                float w=filmGuard,r=filmRecoil;
                filmStance.Shift(0,(.085f+.085f*r)*w,-.075f*r*w);
                chest.rotation=Quaternion.AngleAxis((12-25*r)*w,root.right)*chest.rotation;
                head.rotation=Quaternion.AngleAxis((-16+21*r)*w,root.right)*head.rotation;
                var wrist=root.TransformPoint(.21f+.14f*filmPry,1.21f-.13f*r+.26f*filmPry,.39f-.095f*r+.12f*filmPry);
                PoseRightArm(Vector3.Lerp(hand.position,wrist,w),hand.rotation,root.TransformDirection(1,-1,-.32f));
                DirectBar(new Vector3(-1,.33f-.22f*r+.44f*filmPry,.04f),w);
                if(clawContact>0){
                    void Catch(Transform tip,float offset,float side){
                        var mid=tip.parent;
                        var rest=player.crowbar.TransformPoint(.015f,offset,0)+root.forward*.048f;
                        var pole=root.right*side+Vector3.up*.48f;
                        SolveArm(mid.parent,mid,tip,Vector3.Lerp(tip.position,rest,clawContact),tip.rotation,pole);
                    }
                    Catch(filmRig.left,.255f,1);
                    Catch(filmRig.right,.518f,-1);
                }
            }else if(filmEvade>0){
                var root=player.transform;
                float w=filmEvade;
                chest.rotation=Quaternion.AngleAxis(-24*w,root.right)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(13*w,root.right)*head.rotation;
                var wrist=root.TransformPoint(.23f,1.13f,.31f);
                PoseRightArm(Vector3.Lerp(hand.position,wrist,w),hand.rotation,root.TransformDirection(1,-1,-.42f));
                DirectBar(new(-.66f,.74f,.31f),w);
            }else player.FitToolToHand();
            if(filmSwing>-.2f&&filmSwing<.29f)player.FilmTrail(filmSwing);
            player.DrawBedImpact();
        }

        static void FilmMotion(Animation actor,string name,float duration){
            var state=actor[name];
            state.speed=state.length/duration;
            state.time=0;
            state.wrapMode=name=="Walk"?WrapMode.Loop:WrapMode.ClampForever;
            actor.CrossFade(name,.055f);
        }

        IEnumerator FilmDuel(Animation patient){
            var actor=patient.transform;
            var hero=player.transform;
            var landing=actor.position;
            var stand=landing-Vector3.right*2.38f;
            stand.y=hero.position.y;
            player.Teleport(stand);
            hero.rotation=Quaternion.LookRotation(Vector3.right);
            player.yaw=90;
            player.SetPlayerVisible(true);
            int tool=player.Tool;
            if(tool!=1)player.ToggleEquipment(1);
            player.ShowEquipment(true);
            filmStance=new WindowStance(player);
            filmSwing=-1;
            player.flashlight.intensity=12;
            try{
                FilmMotion(patient,"Idle",2.6f);
                // Finish the drop in the close-up, with the impact leading the roar.
                const float impact=.10f;
                bool landed=false;
                yield return Shot(impact+1.54f,v=>{
                    float t=v*(impact+1.54f)-impact;
                    float u=Clamp01(t/1.54f);
                    float height=t<0?-3.4f*t:-.08f*Sin(PI*Clamp01(t/.17f));
                    actor.position=landing+Vector3.up*height;
                    if(!landed&&t>=0){
                        landed=true;
                        FilmSound("WardAudio/SpiderLand",.68f);
                        FilmSound("WardAudio/SpiderRoar",.72f);
                    }
                    float roar=EaseFilm((u-.08f)/.18f)*(1-EaseFilm((u-.68f)/.31f));
                    // Only the landing roar opens the secondary eyes. The hanging hiss uses the jaw alone.
                    filmRig.ocelli=EaseFilm((u-.245f)/.074f)*(1-EaseFilm((u-.72f)/.15f));
                    float shudder=Sin(u*64)*roar;
                    filmRig.gape=roar*(.97f+.03f*Sin(77*u));
                    filmRig.roll=-33+46*EaseFilm((u-.07f)/.16f)-22*EaseFilm((u-.65f)/.32f)+shudder*4;
                    filmRig.snap=roar*.77f;
                    var eye=landing+new Vector3(-2.16f+.48f*roar,1.39f+.07f*u,.28f-.23f*u);
                    filmRig.gaze=eye;
                    filmRig.stare=roar;
                    FilmShot(eye,landing+new Vector3(-.57f,1.43f+.65f*height,0),43-14*roar,roar*.68f+(landed?1.4f*Exp(-29*u):0));
                });
                filmRig.ocelli=filmRig.snap=filmRig.gape=0;
                FilmShot(new(-12.26f,1.44f,20.31f),new(-12.72f,1.14f,18.62f),57);
                opening.Begin(player,ArrivalDialogue.Scene.FilmChallenge);
                while(opening.BlocksInput)yield return null;
                yield return FilmExchange(patient,stand,landing);
                yield return FilmRiposte(patient);
            }finally{
                filmGuard=filmRecoil=clawContact=filmDuck=filmEvade=filmHook=filmPry=0;
                filmStance=null;
                if(player&&tool!=1)player.ToggleEquipment(tool==0?1:tool);
            }
        }

        IEnumerator FilmRiposte(Animation patient){
            const float miss=.29f,evaded=.42f,slam=evaded+.5f;
            const float launch=slam+.30f,flight=.49f,touchdown=launch+flight,turn=touchdown+.22f;
            var hero=player.transform;
            var actor=patient.transform;
            var start=hero.position;
            var origin=actor.position;
            var facing=actor.rotation;
            var rig=filmRig;
            var finish=origin+Vector3.right*1.42f;
            var strike=finish+Vector3.left*.93f;
            var eye=new Vector3(-12.63f,1.03f,20.10f);
            float previous=-1;
            player.Timed("ArcOut",.57f,.045f);
            player.FilmWindup(false);
            // Keep the pinned attack under the arm pose until the escape, with no idle transition.
            yield return Shot(turn,u=>{
                float t=u*turn;
                bool On(float at)=>previous<at&&t>=at;
                float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                clawContact=1-E(0,.115f);
                filmGuard=1-E(.025f,.14f);
                filmRecoil=.58f*filmGuard;
                float hop=E(.115f,evaded);
                float coil=E(.025f,.16f)*(1-E(.16f,.34f))+.68f*E(.31f,evaded)*(1-E(evaded,.66f));
                float lift=E(evaded+.05f,slam-.15f);
                float hit=E(slam-.15f,slam);
                float rise=lift-hit;
                float shock=t<slam?0:Exp(-11*(t-slam));
                float crouch=hit*(1-E(slam+.08f,turn));
                float air=4*hop*(1-hop);
                actor.SetPositionAndRotation(Vector3.Lerp(origin,finish,hop)+Vector3.up*(.26f*air+.08f*rise-.09f*crouch-.09f*coil),
                    facing*Quaternion.Euler(9*coil-6*air-14*rise+21*crouch,-12*coil,6*air));
                rig.roll=-19+42*hop-50*lift+27*hit;
                rig.gape=.82f*lift*(1-E(slam,turn));
                float chop=E(slam-.235f,slam);
                rig.stamp=E(0,.17f)*(1-E(slam+.11f,turn));
                rig.Overhead(lift,chop,E(slam-.15f,slam+.025f));
                rig.withdraw=E(.055f,.22f)*(1-lift);
                rig.clawHeight=1.19f+.17f*air-.14f*coil+.67f*lift-1.82f*chop;
                if(On(.095f))FilmSound("WardAudio/SpiderRake",.33f);
                if(On(evaded))FilmSound("WardAudio/SpiderLand",.36f);
                if(On(slam)){
                    FilmSound("Foley/FilmSpiderFloorSlam",.84f);
                    rig.ThrowDust(strike);
                }
                filmSwing=t-miss;
                if(t<.55f)player.SwingBedStrike(miss-t);
                if(On(.56f))player.Animate("Idle",.14f);
                if(On(slam+.095f))player.Timed("Load",launch-slam-.095f,.045f);
                if(On(launch))player.Timed("Jump",flight,.04f);
                if(On(touchdown)){
                    player.Timed("Land",.31f,.04f);
                    FilmSound("WardAudio/Steps/HororaStep3",.41f);
                }
                previous=t;
                float elapsed=Clamp(t-launch,0,flight);
                float jump=elapsed/flight;
                float altitude=4.905f*elapsed*(flight-elapsed);
                filmEvade=E(slam,launch+.05f)*(1-E(touchdown+.025f,turn));
                hero.position=start+Vector3.right*(.38f*E(.07f,.36f)-1.08f*jump)+Vector3.up*altitude;
                if(t>=slam+.24f){
                    // Stay on the same side of the action. Leave space to see her feet clear the tiles.
                    float settle=E(touchdown,turn);
                    float follow=E(launch,touchdown+.1f);
                    var closeEye=Vector3.Lerp(new(-12.48f,1.31f,19.75f),new(-13.19f,1.27f,19.65f),follow);
                    var look=hero.position+new Vector3(.18f-.11f*settle,.88f+.18f*settle-altitude*.09f,0);
                    float bounce=t<touchdown?0:Exp(-17*(t-touchdown));
                    player.flashlight.intensity=5.3f;
                    FilmShot(closeEye,look,61+5*jump-17*settle,.68f*bounce);
                    return;
                }
                var focus=(hero.position+actor.position)*.5f+Vector3.up*(1.22f+.16f*air-.17f*hop-.31f*hit);
                var at=Vector3.Lerp(eye,new(-12.68f,2.61f,19.85f),E(.05f,.63f));
                at+=new Vector3(.05f*Sin(87*t),-.1f*Cos(74*t),.11f)*shock;
                FilmShot(at,focus,59+10*hop-8*shock,3.6f*shock);
            });
            // Cut to the already turned spider after Horora lands.
            actor.rotation=CrawlFacing(filmSill-actor.position);
            player.flashlight.intensity=12;
            player.Animate("Idle",.10f);
            filmSwing=-1;
            yield return SmashFilmDoor(patient);
        }

        // The other foreleg darts over a low sidestep. Catch the next grab high
        // on the bar and drive both wrists apart before the finishing blows.
        IEnumerator FilmPress(Animation patient){
            const float jab=.45f,hook=.92f,catchAt=1.77f,butt=2.32f,smash=2.72f,duration=3.12f;
            var rig=filmRig;
            var hero=player.transform;
            var actor=rig.root;
            var heroStart=hero.position;
            var monsterStart=actor.position;
            var facing=actor.rotation;
            float previous=-1;
            FilmMotion(patient,"AttackScythe",1.08f);
            player.Animate("Idle",.12f);
            yield return Shot(duration,u=>{
                float t=u*duration;
                bool On(float at)=>previous<at&&t>=at;
                float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                float Pulse(float at)=>t<at?0:Exp(-15*(t-at));
                float dart=E(.18f,jab)-E(.56f,1.03f);
                float dodge=E(.13f,.43f)-E(.6f,1.06f);
                float rake=E(.04f,.31f)-E(.64f,.93f);
                float hookUp=E(.62f,1.03f);
                float reel=E(hook,1.16f)-E(1.25f,1.52f);
                float lunge=E(1.31f,catchAt)-E(1.94f,2.24f);
                float buckle=E(smash,2.86f)-E(2.86f,duration);
                float brace=E(1.48f,catchAt)-E(1.97f,2.20f);
                float pry=E(1.81f,2.08f);
                float drive=E(2.05f,butt)+E(2.46f,smash);
                float stagger=E(butt,2.48f)+E(smash,3.01f);

                filmDuck=dodge;
                filmHook=E(.54f,.75f)-E(1.05f,1.31f);
                hookPhase=hookUp;
                filmGuard=brace;
                filmRecoil=.44f*(E(catchAt,1.83f)-E(1.83f,2.02f));
                clawContact=E(1.65f,catchAt)-E(1.95f,2.07f);
                filmPry=pry*brace;
                rig.thrust=rake;
                rig.extension=dart;
                rig.stamp=E(1.20f,1.54f)-E(2.08f,2.33f);
                rig.Overhead(0,0,0);
                rig.withdraw=1-lunge;
                rig.clawHeight=1.23f+.39f*(1-lunge)+.23f*pry;
                rig.gape=.65f*dart+.91f*lunge+.38f*reel;
                rig.snap=.65f*dart+.51f*lunge;
                rig.roll=-52*dart+36*reel+32*lunge-29*Pulse(butt)+32*Pulse(smash)-21*buckle;
                actor.rotation=facing*Quaternion.Euler(12*dart-13*reel+9*lunge-14*buckle,
                    -21*dart+14*reel+12*Pulse(butt),-13*dart+8*reel);
                float push=.16f*drive;
                float closeIn=E(2.31f,smash)-E(smash,duration);
                float follow=E(.67f,hook)-E(hook,1.17f);
                hero.position=heroStart+new Vector3(-.16f*dodge+.29f*hookUp-.12f*lunge+push+.19f*follow+.085f*closeIn,0,-.34f*dodge);
                actor.position=monsterStart+new Vector3(-.35f*dart+.13f*reel-.02f*lunge-.18f*follow
                    -.19f*E(1.88f,2.12f)+.40f*stagger-.14f*closeIn,.13f*lunge-.10f*reel-.09f*buckle,.16f*dart);

                if(On(.21f))FilmSound("WardAudio/SpiderRake",.51f);
                if(On(.60f)){
                    player.Timed("ArcIn",.64f,.05f);
                    player.FilmWindup(false);
                }
                if(On(1.27f)){
                    FilmMotion(patient,"AttackPin",1.27f);
                    FilmSound("Foley/FilmSpiderLunge",.63f);
                }
                if(On(catchAt)){
                    FilmSound("Foley/FilmSpiderParry",.78f);
                    player.FilmBlock(hero.TransformPoint(0,1.24f,.41f),false);
                }
                if(On(2.09f)){
                    player.Timed("ArcOut",.43f,.04f);
                    player.FilmWindup(false);
                }
                if(On(2.47f)){
                    player.Timed("ArcDown",.51f,.035f);
                    player.FilmWindup(true);
                }
                float at=t<.60f?-1:t<1.28f?hook:t<2.09f?-1:t<2.47f?butt:smash;
                filmSwing=at<0?-1:t-at;
                if(at>=0){
                    player.SwingBedStrike(at-t);
                    if(On(at)){
                        player.BedImpact(hero.TransformPoint(0,at==hook?1.4f:1.12f,.91f),Vector3.left);
                        FilmMotion(patient,at==hook?"HitRight":at==butt?"HitLeft":"HitHeavy",at==smash?.62f:.39f);
                    }
                }
                float punch=1.8f*Pulse(hook)+1.5f*Pulse(catchAt)+1.4f*Pulse(butt)+2.5f*Pulse(smash);
                player.flashlight.intensity=12+3*punch;
                var focus=(hero.position+actor.position)*.5f+Vector3.up*(1.10f-.24f*dodge+.16f*lunge);
                var eye=t<1.26f?Vector3.Lerp(new(-12.97f,1.48f,20.16f),new(-12.16f,1.42f,20.01f),E(0,1.15f)):
                    Vector3.Lerp(new(-13.36f,1.39f,20.12f),new(-12.11f,1.56f,20.17f),E(1.34f,2.92f));
                FilmShot(eye,focus,62-7*lunge-2*punch,punch);
                previous=t;
            });
            actor.rotation=facing;
            filmSwing=-1;
        }

        IEnumerator FilmExchange(Animation patient,Vector3 stand,Vector3 landing){
            const float parry=1.19f,first=1.64f,second=1.96f,third=2.42f,block=3.97f;
            var hero=player.transform;
            var actor=patient.transform;
            var rig=filmRig;
            float previous=-1;
            FilmMotion(patient,"AttackScythe",.97f);
            const float pressAt=2.85f;
            float gained=0;
            yield return Shot(pressAt,u=>Frame(pressAt*u));
            float beforePress=hero.position.x;
            yield return FilmPress(patient);
            gained=hero.position.x-beforePress;
            yield return Shot(4.52f-pressAt,u=>Frame(Lerp(pressAt,4.52f,u)));

            void Frame(float t){
                bool On(float at)=>previous<at&&t>=at;
                float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                float Pulse(float at)=>t<at?0:Exp(-16*(t-at));
                // Dip under the sickle leg, catch the diving bite and drive back into the opening.
                filmDuck=E(.15f,.41f)*(1-E(.56f,.91f));
                rig.sweep=Clamp01((t-.13f)/.67f);
                float bite=E(.83f,1.17f)*(1-E(1.26f,1.54f));
                float catchBar=E(1.02f,1.18f)*(1-E(1.29f,1.45f));
                float slam=E(3.23f,3.88f);
                filmGuard=catchBar+slam;
                float force=E(block+.08f,block+.27f);
                filmRecoil=.47f*E(parry,1.3f)*(1-E(1.3f,1.45f))+force*(1-.42f*E(4.26f,4.52f));
                clawContact=E(block-.13f,block);
                float raise=E(2.89f,3.57f);
                float chop=E(3.65f,block);
                rig.stamp=raise*(1-clawContact);
                rig.withdraw=0;
                rig.Overhead(raise,chop,E(3.73f,block));
                rig.clawHeight=1.20f+.61f*raise-.61f*chop;
                rig.snap=bite;
                rig.gape=.92f*E(.72f,1.06f)*(1-E(1.23f,1.43f))+E(2.92f,3.58f)*(1-E(4.02f,4.38f));
                rig.roll=28*Sin(PI*rig.sweep)-54*bite+16*Pulse(first)-23*Pulse(second)
                    +57*E(2.65f,3.34f)-76*E(3.36f,3.51f)+6*Sin(t*49)*rig.gape;

                float h=-.24f*E(.12f,.53f)+.36f*E(.81f,1.14f)-.19f*E(parry,1.35f)
                    +.37f*E(1.39f,first)+.24f*E(1.74f,second)+.31f*E(2.15f,third)
                    -.34f*E(2.58f,3.01f)-.57f*force;
                float m=-.85f*E(.06f,.46f)+.46f*E(.54f,.88f)-.42f*E(.95f,parry)
                    +.13f*E(parry,1.44f)+.16f*E(first,1.83f)+.21f*E(second,2.14f)+.52f*E(third,2.84f)
                    -.36f*E(3.57f,block)-.57f*force;
                // Keep the ground won in the counters until the pin shoves both back.
                float advance=gained*(1-force);
                h+=advance;
                m+=advance;
                hero.position=stand+Vector3.right*h-Vector3.forward*(.22f*filmDuck);
                actor.position=landing+Vector3.right*m+Vector3.up*(.13f*Sin(PI*E(.84f,parry)));
                if(On(.23f))FilmSound("Foley/FilmSpiderLunge",.6f);
                if(On(.8f)){
                    FilmMotion(patient,"AttackBite",1.33f);
                    FilmSound("Foley/FilmSpiderLunge",.74f);
                }
                if(On(parry)){
                    FilmMotion(patient,"HitRight",.48f);
                    FilmSound("Foley/FilmSpiderParry",.73f);
                    player.FilmBlock(hero.TransformPoint(0,1.28f,.445f),false);
                }

                void Counter(float at,string arc,float duration,string flinch,bool heavy){
                    if(On(at-duration*(heavy?.49f:.42f))){
                        player.Timed(arc,duration,.036f);
                        player.FilmWindup(heavy);
                    }
                    player.SwingBedStrike(at-t);
                    filmSwing=t-at;
                    if(On(at)){
                        player.BedImpact(hero.TransformPoint(0,heavy?1.1f:1.24f,.9f),Vector3.left);
                        FilmMotion(patient,flinch,heavy?.61f:.33f);
                    }
                }
                if(t>=1.44f&&t<1.79f)Counter(first,"ArcIn",.42f,"HitLeft",false);
                else if(t>=1.79f&&t<2.15f)Counter(second,"ArcOut",.39f,"HitRight",false);
                else if(t>=2.15f&&t<2.75f)Counter(third,"ArcDown",.53f,"HitHeavy",true);
                else filmSwing=-1;
                if(On(2.87f)){
                    player.Animate("Idle",.11f);
                    FilmSound("WardAudio/SpiderAlert",.49f);
                    FilmMotion(patient,"AttackPin",2.39f);
                }
                if(On(3.68f))FilmSound("WardAudio/SpiderRake",.47f);
                if(On(block)){
                    patient["AttackPin"].normalizedTime=.455f;
                    patient["AttackPin"].speed=0;
                    FilmSound("Foley/FilmSpiderBlock",.94f);
                    player.FilmBlock(hero.TransformPoint(0,1.29f,.46f),true);
                }

                var focus=(actor.position+hero.position)*.5f+Vector3.up*(1.05f-.14f*filmDuck+.18f*E(2.55f,3.25f));
                var eye=Vector3.Lerp(new(-12.89f,1.37f,20.22f),new(-12.46f,1.54f,20.27f),E(0,.88f));
                eye=Vector3.Lerp(eye,new(-12.97f,1.48f,20.16f),E(.91f,2.66f));
                if(t>pressAt)eye=Vector3.Lerp(new(-13.64f,1.34f,19.61f),new(-12.63f,1.03f,20.10f),E(3.45f,block))+Vector3.right*advance;
                float kick=1.9f*Pulse(parry)+1.4f*Pulse(first)+1.82f*Pulse(second)+2.6f*Pulse(third);
                float fov=63-9*bite-12*E(2.85f,3.49f)+8*E(3.59f,3.9f)-2*kick;
                // Keep the first contact still for 80 ms, then push both bodies back under the bar.
                float age=Max(0,t-block);
                float shock=t<block?0:Exp(-8.5f*age);
                eye+=new Vector3(.102f*Cos(78*age),-.091f*Sin(91*age),.157f*Cos(56*age))*shock;
                player.flashlight.intensity=12+19*shock+3*kick;
                FilmShot(eye,focus,fov-10*shock+6*Sin(PI*force),kick);
                player.view.transform.rotation*=Quaternion.Euler(-5.8f*Cos(72*age)*shock,4.3f*Sin(91*age)*shock,6.3f*Cos(55*age)*shock);
                previous=t;
            }
        }
    }

    public partial class HororaPlayer {
        internal void FilmWindup(bool slam){
            slashCount=0;
            strikes.Begin(1,slam);
        }
        internal void FilmTrail(float t)=>DrawSwing(crowbar.TransformPoint(.014f,.649f,0),crowbar.TransformPoint(.029f,.113f,.004f),t);
        internal void FilmBlock(Vector3 point,bool slam){
            StrikeBurst(point,-transform.forward,false);
            if(!slam)return;
            for(int i=-1;i<=1;i++)
                StrikeBurst(point+transform.right*(.14f*i),(Vector3.up-transform.forward+transform.right*i).normalized,false);
        }
    }
}
