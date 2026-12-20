using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // A separate instance keeps the scripted spider out of the combat roster.
        sealed class FilmSpider : System.IDisposable {
            internal readonly Animation motion;
            internal readonly Transform root,head,left,right,scythe;
            readonly SkinnedMeshRenderer skin;
            readonly Mesh mask;
            readonly Material teeth;
            internal float gape,roll,sweep,snap,stare;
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
                mask=Instantiate(skin.sharedMesh);
                NeuroSpiderScare.ShapeJaw(mask,System.Array.IndexOf(skin.bones,head));
                skin.sharedMesh=mask;
                teeth=new Material(Resources.Load<Shader>("SpiderThroat")){
                    mainTexture=Resources.Load<Texture2D>("SpiderFangs")
                };
                skin.sharedMaterials=new[]{skin.sharedMaterial,teeth};
            }
            Material dust;
            PatientParticles plume;
            float impactTime;
            internal float stamp,clawHeight;
            internal void ThrowDust(Vector3 hit){
                // CastRush's floor puffs are world-space. Leave them behind as the spider runs.
                dust=new Material(Resources.Load<Shader>("CastRush"));
                const int count=30;
                var marks=new Vector4[count];
                for(int i=0;i<count;i++){
                    float angle=i*2.4f;
                    var p=hit+new Vector3(.29f*Sin(angle),.025f,.36f*Cos(angle));
                    marks[i]=new Vector4(p.x,p.y,p.z,-1-.007f*(i%10));
                }
                dust.SetVectorArray("_Marks",marks);
                dust.SetVector("_Forward",Vector3.right);
                impactTime=Time.time;
                const int quads=48*5+24+8*count;
                plume=new PatientParticles(root.parent,dust,quads);
                plume.Draw(quads,hit);
            }
            void PlantClaw(Transform tip,float side){
                var mid=tip.parent;
                var target=root.position+root.forward*1.06f+root.right*(.33f*side);
                target.y=clawHeight;
                SolveArm(mid.parent,mid,tip,Vector3.Lerp(tip.position,target,stamp),tip.rotation,
                    root.right*side+Vector3.up*.57f);
            }
            internal void Pose(){
                if(dust){
                    float age=Time.time-impactTime;
                    if(age<.65f)dust.SetVector("_Timing",new Vector4(age,-1,0,0));
                    else plume.Hide();
                }
                if(stamp>0){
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
                    var target=direction*Quaternion.Euler(-6,0,roll)*Quaternion.Inverse(NeuroSpiderScare.faceFrame);
                    head.rotation=Quaternion.Slerp(head.rotation,target,stare);
                }
                skin.SetBlendShapeWeight(mask.blendShapeCount-1,gape*100);
                teeth.SetFloat("_Open",gape);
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
                Destroy(teeth);
            }
        }

        FilmSpider filmRig;
        WindowStance filmStance;
        float filmGuard,filmRecoil,clawContact,filmDuck,filmSwing;
        static readonly Vector3 filmLanding=new(-11.46f,.026f,18.61f);
        IEnumerator FilmAmbush(SilkLayer strands){
            var cam=player.view.transform;
            var prior=cam.position;
            var start=cam.rotation;
            var eye=new Vector3(-14.21f,1.26f,18.82f);
            var hole=new Vector3(-12.25f,3.62f,19.25f);
            var upView=Quaternion.LookRotation(hole-eye);
            var light=player.flashlight;
            FilmSound("Foley/FilmSpiderDescent",.66f);
            player.SetPlayerVisible(false);
            yield return Shot(.86f,u=>{
                float v=EaseFilm((u-.14f)/.86f);
                var at=Vector3.Lerp(prior,eye,v);
                light.intensity=Lerp(4.7f,1.28f,v);
                FilmShot(at,at+Quaternion.Slerp(start,upView,v)*Vector3.forward,Lerp(60,42,v),.1f*v);
            });
            using var rig=new FilmSpider(fluoroscopy.transform);
            filmRig=rig;
            try{
                FilmMotion(rig.motion,"Idle",2.4f);
                var face=Quaternion.LookRotation(Vector3.left);
                bool hiss=false,drop=false,landed=false;
                yield return Shot(2.64f,u=>{
                    float t=2.64f*u;
                    float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                    float slip=E(.04f,.87f),turn=E(1.89f,2.015f),fall=Pow(Clamp01((t-1.45f)/.70f),2);
                    float rattle=Sin(34*t)*E(.69f,.87f)*(1-E(1.14f,1.49f));
                    rig.gape=E(.71f,1.04f)*(1-E(1.63f,2.15f));
                    rig.roll=48*E(.31f,.77f)-74*E(.91f,1.02f)+26*turn+4*rattle;
                    var pivot=Vector3.Lerp(hole+new Vector3(.1f,.92f,0),hole+new Vector3(.28f,-1.01f,-.24f),slip);
                    pivot=Vector3.Lerp(pivot,filmLanding+Vector3.up*.85f,fall);
                    pivot+=Vector3.forward*(.075f*Sin(t*5)*(1-turn));
                    var spin=face*Quaternion.Euler(0,7*rattle,(179+5*Sin(4*t))*(1-turn));
                    rig.root.SetPositionAndRotation(pivot-spin*Vector3.up*.85f,spin);
                    strands.Begin();
                    for(int j=-1;j<=1;j++){
                        var d=Vector3.forward*j;
                        strands.Line(hole+d*.17f,pivot+d*.032f,.009f,new Color(.75f,.86f,.94f,.85f*(1-turn)));
                    }
                    strands.Submit();
                    if(!hiss&&t>=.88f){hiss=true;FilmSound("WardAudio/SpiderAlert",.37f);}
                    if(!drop&&t>=1.49f){drop=true;FilmSound("WardAudio/SpiderDrop",.52f);}
                    if(!landed&&t>=2.15f){landed=true;FilmSound("WardAudio/SpiderLand",.68f);}
                    float close=E(.42f,1.11f)*(1-E(1.42f,1.93f));
                    var focus=Vector3.Lerp(hole,pivot+spin*new Vector3(0,.52f,.47f),E(.12f,.89f));
                    focus=Vector3.Lerp(focus,pivot+Vector3.up*.11f,E(1.37f,1.82f));
                    var at=eye+new Vector3(.22f,.35f,.21f)*close;
                    rig.gaze=at;
                    rig.stare=E(.04f,.38f)*(1-E(1.39f,1.71f));
                    float shock=t<2.15f?0:Exp(-13*(t-2.15f));
                    light.intensity=1.28f+5.8f*E(.48f,.82f)+2*turn+.7f*rattle;
                    FilmShot(at,focus,47-12*close+10*turn-6*shock,2.3f*shock+.29f*rattle);
                });
                yield return FilmDuel(rig.motion);
            }finally{filmRig=null;}
        }
        void PoseFilmFight(){
            filmRig.Pose();
            if(filmStance==null)return;
            if(filmDuck>0){
                var root=player.transform;
                filmStance.Shift(.11f*filmDuck,.31f*filmDuck,-.09f*filmDuck);
                chest.rotation=Quaternion.AngleAxis(49*filmDuck,root.right)*Quaternion.AngleAxis(-26*filmDuck,root.up)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(-26*filmDuck,root.right)*head.rotation;
                DirectBar(new(-.36f,.18f,1),filmDuck);
            }else if(filmGuard>0){
                var root=player.transform;
                float w=filmGuard,r=filmRecoil;
                filmStance.Shift(0,(.085f+.085f*r)*w,-.075f*r*w);
                chest.rotation=Quaternion.AngleAxis((12-25*r)*w,root.right)*chest.rotation;
                head.rotation=Quaternion.AngleAxis((-16+21*r)*w,root.right)*head.rotation;
                var wrist=root.TransformPoint(.21f,1.21f-.13f*r,.39f-.095f*r);
                PoseRightArm(Vector3.Lerp(hand.position,wrist,w),hand.rotation,root.TransformDirection(1,-1,-.32f));
                DirectBar(new Vector3(-1,.33f-.22f*r,.04f),w);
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
                FilmSound("WardAudio/SpiderRoar",.72f);
                yield return Shot(1.54f,u=>{
                    float roar=EaseFilm((u-.08f)/.18f)*(1-EaseFilm((u-.68f)/.31f));
                    float shudder=Sin(u*64)*roar;
                    filmRig.gape=roar*(.97f+.03f*Sin(77*u));
                    filmRig.roll=-33+46*EaseFilm((u-.07f)/.16f)-22*EaseFilm((u-.65f)/.32f)+shudder*4;
                    filmRig.snap=roar*.77f;
                    var eye=landing+new Vector3(-2.16f+.48f*roar,1.39f+.07f*u,.28f-.23f*u);
                    filmRig.gaze=eye;
                    filmRig.stare=roar;
                    FilmShot(eye,landing+new Vector3(-.57f,1.43f,0),43-14*roar,roar*.68f);
                });
                filmRig.snap=filmRig.gape=0;
                FilmShot(new(-12.26f,1.44f,20.31f),new(-12.72f,1.14f,18.62f),57);
                opening.Begin(player,ArrivalDialogue.Scene.FilmChallenge);
                while(opening.BlocksInput)yield return null;
                yield return FilmExchange(patient,stand,landing);
                yield return FilmRiposte(patient);
            }finally{
                filmGuard=filmRecoil=clawContact=filmDuck=0;
                filmStance=null;
                if(player&&tool!=1)player.ToggleEquipment(tool==0?1:tool);
            }
        }

        IEnumerator FilmRiposte(Animation patient){
            const float miss=.29f,evaded=.42f,slam=evaded+.5f,retreat=slam+.08f,turn=slam+.35f;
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
            FilmMotion(patient,"Idle",1);
            yield return Shot(turn,u=>{
                float t=u*turn;
                bool On(float at)=>previous<at&&t>=at;
                float E(float a,float b)=>EaseFilm(InverseLerp(a,b,t));
                clawContact=1-E(0,.07f);
                filmGuard=1-E(.025f,.14f);
                filmRecoil=.58f*filmGuard;
                float hop=E(.14f,evaded);
                float lift=E(evaded+.05f,slam-.15f);
                float hit=E(slam-.15f,slam);
                float rise=lift-hit;
                float shock=t<slam?0:Exp(-11*(t-slam));
                float crouch=hit*(1-E(slam+.08f,turn));
                float air=4*hop*(1-hop);
                actor.SetPositionAndRotation(Vector3.Lerp(origin,finish,hop)+Vector3.up*(.32f*air+.08f*rise-.09f*crouch),
                    facing*Quaternion.Euler(-16*air-19*rise+26*crouch,0,0));
                rig.roll=-19+42*hop-50*lift+27*hit;
                rig.gape=.82f*lift*(1-E(slam,turn));
                rig.stamp=lift*(1-E(slam+.11f,turn));
                rig.clawHeight=1.86f-1.82f*hit;
                if(On(.095f))FilmSound("WardAudio/SpiderRake",.33f);
                if(On(evaded))FilmSound("WardAudio/SpiderLand",.36f);
                if(On(slam)){
                    FilmSound("WardAudio/CrawlerImpact",.72f);
                    FilmSound("Foley/CastTileBreak",.52f);
                    rig.ThrowDust(strike);
                }
                filmSwing=t-miss;
                if(t<.55f)player.SwingBedStrike(miss-t);
                if(On(.56f))player.Animate("Idle",.14f);
                if(On(retreat))player.UpdateGait(1.52f,false,true);
                hero.position=start+Vector3.right*(.38f*E(.07f,.36f)-.56f*E(retreat,retreat+.37f));
                var focus=(hero.position+actor.position)*.5f+Vector3.up*(1.22f+.16f*air-.17f*hop-.31f*hit);
                var at=Vector3.Lerp(eye,new(-12.68f,2.61f,19.85f),E(.05f,.63f));
                at+=new Vector3(.05f*Sin(87*t),-.1f*Cos(74*t),.11f)*shock;
                FilmShot(at,focus,59+10*hop-8*shock,3.6f*shock);
                previous=t;
            });
            // Cut on the recoil. The next frame already faces the exit.
            actor.rotation=CrawlFacing(filmSill-actor.position);
            filmSwing=-1;
            yield return SmashFilmDoor(patient,start-Vector3.right*.18f);
        }

        IEnumerator FilmExchange(Animation patient,Vector3 stand,Vector3 landing){
            const float parry=1.19f,first=1.64f,second=1.96f,third=2.42f,block=3.97f;
            var hero=player.transform;
            var actor=patient.transform;
            var rig=filmRig;
            float previous=-1;
            FilmMotion(patient,"AttackScythe",.97f);
            yield return Shot(4.52f,u=>{
                float t=4.52f*u;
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
                if(t>=2.85f)eye=Vector3.Lerp(new(-13.89f,1.34f,19.61f),new(-12.63f,1.03f,20.10f),E(3.45f,block));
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
            });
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
