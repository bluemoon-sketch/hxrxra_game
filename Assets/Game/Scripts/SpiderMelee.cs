using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    internal sealed partial class SpiderNest {
        internal bool CanSkitter(Vector3 from,Vector3 step,float radius){
            var to=from+step;
            var local=transform.InverseTransformPoint(to);
            if(local.x<area.xMin+radius||local.x>area.xMax-radius||
               local.z<area.yMin+radius||local.z>area.yMax-radius)return false;
            return Free(to,radius)&&!Physics.CapsuleCast(from+Vector3.up*(radius+.05f),
                from+Vector3.up*(1.65f-radius),radius,step.normalized,step.magnitude,1,QueryTriggerInteraction.Ignore);
        }
    }

    public sealed partial class WardMonster {
        enum SpiderMove { Pierce, Scissors, Flurry, Flank, Retreat, Sidestep }
        static readonly float[][] spiderBeats={
            new[]{.46f,.81f,1.53f},new[]{.89f},
            new[]{.48f,.71f,.94f,1.17f,1.4f,1.63f},new[]{.87f},
            System.Array.Empty<float>(),System.Array.Empty<float>()
        };
        Transform[] supportLegs;
        SpiderMove spiderMove;
        int spiderChoice,spiderBeat,evadeCount,pressure;
        bool classicNext;
        float evadeReady,pressureUntil;
        Vector3 spiderStep;
        float[] Beats=>spiderBeats[(int)spiderMove];
        bool Evading=>spiderMove is SpiderMove.Retreat or SpiderMove.Sidestep;
        bool Pincers=>spiderMove==SpiderMove.Scissors;
        bool Flanking=>spiderMove==SpiderMove.Flank;
        bool Flurry=>spiderMove==SpiderMove.Flurry;
        float ToeReach=>Pincers?1.86f:Flanking?1.98f:Flurry?1.64f:spiderBeat==2?1.97f:1.8f;
        float ToeCos=>Mathf.Cos(Mathf.Deg2Rad*(Pincers?62:Flanking?76:Flurry?42:spiderBeat==2?40:28));

        void SpiderPressure(){
            if(Time.time>pressureUntil)pressure=0;
            pressure++;
            pressureUntil=Time.time+1.85f;
        }

        bool TrySpiderMelee(bool visible,Vector3 d){
            if(!visible||cooldown>0||tour.player.hp<=0||!Clear(tour.player.transform.position,.73f))return false;
            float distance=d.magnitude;
            if(distance<.01f||distance>3.65f)return false;
            var forward=d/distance;
            if(Vector3.Dot(forward,transform.forward)<.91f)return false;
            var right=Vector3.Cross(Vector3.up,forward);
            bool Open(Vector3 offset)=>nest.CanSkitter(transform.position,offset,body.radius+.045f);
            // Evade after pressure, never cancel a committed attack or grant invulnerability.
            if(distance<1.8f&&pressure>=2&&Time.time<pressureUntil&&Time.time>=evadeReady){
                var retreat=-forward*1.48f;
                var side=right*((evadeCount&2)==0?1.42f:-1.42f)-forward*.32f;
                if(!Open(side))side=Vector3.Reflect(side,right);
                bool back=(evadeCount%2==0||!Open(side))&&Open(retreat);
                if(back||Open(side)){
                    BeginSpiderMove(back?SpiderMove.Retreat:SpiderMove.Sidestep,back?retreat:side);
                    evadeCount++;
                    pressure=0;
                    evadeReady=Time.time+6.5f;
                    return true;
                }
            }
            if(classicNext)return false;
            var move=(SpiderMove)(spiderChoice%4);
            var step=Vector3.zero;
            if(move==SpiderMove.Flank){
                float lateral=Mathf.Min(1.23f,distance*.82f);
                step=forward*Mathf.Clamp(distance-.92f,0,1.95f)+right*((spiderChoice&4)==0?lateral:-lateral);
                if(!Open(step))step=Vector3.Reflect(step,right);
                if(!Open(step))move=SpiderMove.Pierce;
            }
            float range=move switch {
                SpiderMove.Flank=>3.65f,SpiderMove.Flurry=>2.85f,SpiderMove.Scissors=>1.72f,_=>1.87f
            };
            if(distance>range)return false;
            if(move!=SpiderMove.Flank)step=Vector3.zero;
            BeginSpiderMove(move,step);
            spiderChoice++;
            classicNext=true;
            return true;
        }

        void BeginSpiderMove(SpiderMove move,Vector3 step){
            spiderMove=move;
            spiderBeat=0;
            spiderHitAt=-10;
            attacking=true;
            contact=false;
            spiderStep=step;
            path.Reset();
            ChangeStage(SpiderStage.Melee,Flurry?"Walk":"Idle");
            if(!Evading)RenderPipelineManager.beginCameraRendering+=DrawSpiderAim;
            if(Flurry){
                // The walk cycle contains two alternating tripod steps.
                clips[Motion].time=0;
                clips[Motion].speed=clips[Motion].length/(2*(Beats[1]-Beats[0]));
            }
            if(Evading||Flanking){
                if(spiderLift)throat.PlayOneShot(spiderLift,.38f);
                if(Flanking&&silkRush)throat.PlayOneShot(silkRush,.22f);
            }else if(spiderRake)throat.PlayOneShot(spiderRake,.49f);
        }
        void EndSpiderMove(){
            RenderPipelineManager.beginCameraRendering-=DrawSpiderAim;
            attacking=false;
            path.Reset();
            cooldown=Evading?.42f:contact?.49f:.82f;
            ChangeStage(SpiderStage.Ground,"Idle");
        }
        void AdvanceSpiderMove(float dt){
            var player=tour.player;
            float before=stageTime-dt;
            if(Evading||Flanking){
                float Hop(float t)=>BiteRamp(t,.11f,.51f);
                var step=spiderStep*(Hop(stageTime)-Hop(before));
                if(step.sqrMagnitude>0)body.Move(step);
                if(before<.51f&&stageTime>=.51f){
                    if(Flanking)SpiderLanding();
                    else{
                        nest.Burst(transform.position+Vector3.up*.11f,.53f);
                        if(spiderLand)throat.PlayOneShot(spiderLand,.48f);
                    }
                }
            }
            if(Evading){
                Turn(Flat(player.transform.position-transform.position),dt);
                if(stageTime>=.65f)EndSpiderMove();
                return;
            }
            // Lock the aim ahead of each contact. Split long frames at every beat.
            while(spiderBeat<Beats.Length){
                float hit=Beats[spiderBeat];
                float lockAt=hit-(Flurry?.14f:Pincers||Flanking?.29f:.21f);
                float steer=Mathf.Max(0,Mathf.Min(stageTime,lockAt)-before);
                var d=Flat(player.transform.position-transform.position);
                if(steer>0&&d.sqrMagnitude>.001f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),(Flanking?345:Flurry?85:148)*steer);
                float advance=Mathf.Max(0,Mathf.Min(stageTime,hit)-before);
                if(!Flanking&&advance>0&&Vector3.Dot(transform.forward,d.normalized)>.84f){
                    float travel=Mathf.Min(Mathf.Max(0,d.magnitude-1.04f),advance*(Flurry?1.14f:.36f));
                    if(travel>0)body.Move(transform.forward*travel);
                }
                if(stageTime<hit)break;
                SpiderContact();
                before=hit;
                spiderBeat++;
            }
            if(stageTime>=Beats[^1]+(Flurry?.35f:.44f))EndSpiderMove();
        }
        void SpiderContact(){
            var p=tour.player;
            var target=p.transform.position;
            var d=Flat(target-transform.position);
            if(Mathf.Abs(target.y-transform.position.y)>1.05f||d.magnitude>ToeReach||
               Vector3.Dot(d.normalized,transform.forward)<ToeCos||!Clear(target,.73f)||
               !Clear(target,p.Crouched?.75f:1.06f)||!tour.SoundPathOpen(transform.position))return;
            bool last=spiderBeat==Beats.Length-1;
            float damage=Pincers?22:Flanking?18:Flurry?5:last?14:6;
            if(!p.ComboImpact(this,contactSound,damage,last?(Flurry?.26f:.43f):.075f,last,spiderBeat%2==0?1:-1,last&&!Flurry))return;
            contact=true;
            spiderHitAt=stageTime;
            SpiderImpact(spiderBeat%2==0?1:-1,last,Flurry);
        }

        void DrawSpiderAim(ScriptableRenderContext context,Camera camera){
            if(spiderStage!=SpiderStage.Melee||spiderBeat>=Beats.Length||camera!=tour.player.view)return;
            float from=spiderBeat==0?(Flanking?.46f:0):Beats[spiderBeat-1]+.04f;
            if(stageTime<from)return;
            if(!warning)warning=new Material(Resources.Load<Shader>("WardenWarning"));
            warning.SetTexture("_Clearance",Texture2D.whiteTexture);
            warning.SetVector("_Origin",transform.position+Vector3.up*.051f);
            warning.SetVector("_Forward",transform.forward);
            warning.SetVector("_Zone",new Vector4(ToeReach,1,1,0));
            warning.SetFloat("_SwipeCos",ToeCos);
            warning.SetFloat("_ImpactTime",-1);
            warning.SetFloat("_Progress",Mathf.InverseLerp(from,Beats[spiderBeat],stageTime));
            var draw=new RenderParams(warning){camera=tour.player.view,worldBounds=new Bounds(transform.position,Vector3.one*6),receiveShadows=false};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
        }

        // Support tripods: L1/R2/L3 and R1/L2/R3. Rebuild from clip time,
        // so a skipped frame, an interrupt or reuse from the pool cannot leave a foot raised.
        Vector3[] spiderFeet;
        void SpiderStride(float delta,float lead,float force,bool followUp=false){
            for(int j=0;j<spiderFeet.Length;j++){
                int pair=j%3;
                int side=j<3?-1:1;
                bool catchStep=(pair==1?-side:side)==lead;
                // Rear pair sets first, outside pair catches the body just before impact.
                if(followUp&&!catchStep)continue;
                float phase=delta+(pair-1)*.036f;
                float step=catchStep?BiteRamp(phase,-.19f,.01f):BiteRamp(phase,-.41f,-.2f);
                float returnStep=catchStep?BiteRamp(phase,.155f,.33f):BiteRamp(phase,0,.14f);
                float arc=4*step*(1-step);
                float reset=4*returnStep*(1-returnStep);
                float reach=(step-returnStep)*(catchStep?1:-.68f);
                spiderFeet[j]+=new Vector3(
                    side*((pair==1?.17f:.095f)*(step-returnStep)-.085f*arc),
                    (pair==2?.235f:.285f)*arc+.086f*reset,
                    (pair==0?.32f:.21f)*reach)*force;
            }
        }

        void PoseSpiderBase(Vector3 shift,Vector3 tilt,float blend,float hop=0){
            var sampled=Matrix4x4.TRS(hip.localPosition,hip.localRotation,hip.localScale);
            hip.localPosition+=shift*blend;
            hip.localRotation*=Quaternion.Euler(tilt*blend);
            for(int j=0;j<supportLegs.Length;j++){
                var leg=supportLegs[j];
                var knee=leg.GetChild(0);
                var tip=knee.GetChild(0);
                int pair=j%3,side=j<3?-1:1;
                var root=sampled.MultiplyPoint3x4(leg.localPosition);
                var foot=sampled.MultiplyPoint3x4(hip.InverseTransformPoint(tip.position));
                var pole=Vector3.ProjectOnPlane(sampled.MultiplyPoint3x4(hip.InverseTransformPoint(knee.position))-root,foot-root);
                // Follow the sampled knee plane, opening the joint as the leg comes off the floor.
                var step=spiderFeet[j];
                if(spiderStage==SpiderStage.Melee&&Flurry){
                    // Accentuate only the swinging feet, preserving the planted half of Walk.
                    float ground=hipRest.y+leg.localPosition.y+knee.localPosition.y+tip.localPosition.y;
                    float lift=Mathf.Clamp01((foot.y-ground)/.16f);
                    step+=new Vector3(side*(pair==1?.16f:.115f),.145f,.09f*(1-pair))*lift;
                }
                step+=new Vector3(-side*.15f,.34f+.12f*pair,.26f-.19f*pair)*hop;
                pole=pole.normalized+new Vector3(.48f*side,.25f,.95f*(1-pair))*step.y;
                new HororaTumble.Limb(leg,knee,tip).Reach(transform,foot+step,pole,blend,true);
                spiderFeet[j]=Vector3.zero;
            }
        }

        void PoseSpiderAttack(){
            bool volley=spiderStage==SpiderStage.Volley;
            if(!volley&&!Feeding&&!(spiderStage==SpiderStage.Ground&&attacking))return;
            float time=volley||Feeding?stageTime:attackTime;
            float duration=clips[Motion].length;
            float blend=BiteRamp(time,0,.12f)*(1-BiteRamp(time,duration-.2f,duration));
            if(blend<=0)return;
            int hits=volley?3:Feeding?2:1;
            float press=0,sway=0;
            for(int i=0;i<hits;i++){
                float hit=volley?duration*(.28f+.22f*i):Feeding?(i==0?FirstClamp:SecondClamp):strike.start*duration;
                float dt=time-hit;
                float side=i%2==0?1:-1;
                float drive=BiteRamp(dt,-.16f,.04f)*(1-BiteRamp(dt,.04f,.31f));
                float wind=BiteRamp(dt,-.47f,-.16f)*(1-BiteRamp(dt,-.16f,0));
                press+=drive-.7f*wind;
                sway+=side*(wind-drive);
                SpiderStride(dt,side,volley||Feeding?.68f:1);
            }
            // Pounce already has airborne foot targets. The web and bite clips also
            // aim at specific points, so keep the extra body travel small there.
            float gain=(volley||Feeding?.38f:1);
            PoseSpiderBase(new Vector3(.09f*sway,-.064f*press,.08f*press)*gain,
                new Vector3(6*press,8*sway,6*sway)*gain,blend);
        }

        float spiderHitAt;
        void PoseSpiderMove(){
            // Briefly resist contact, catching up before the next wind-up.
            // Keep hit tests, aim, movement and player input on the original clock.
            float age=stageTime-spiderHitAt;
            float hold=spiderBeat==Beats.Length?.057f:.032f;
            float t=stageTime-.84f*Mathf.Min(age,hold)*(1-BiteRamp(age,hold,hold+.088f));
            float E(float a,float b)=>BiteRamp(t,a,b);
            float hop=(Evading||Flanking)?Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.11f,.51f,t)):0;
            float height=hop*(Flanking?.44f:.26f);
            float lean=0,turn=0,bank=0,push=0,sway=0,rebound=0;
            float end=Evading?.65f:Beats[^1]+(Flurry?.35f:.44f);
            float blend=E(0,.14f)*(1-E(end-.18f,end));
            int trail=Flanking&&hop>.1f?3:0;
            float weightFX=hop>0?.64f:1;
            int side=Vector3.Dot(spiderStep,transform.right)>0?1:-1;
            if(Evading||Flanking){
                float compress=E(0,.11f)*(1-E(.11f,.23f))+E(.39f,.51f)*(1-E(.51f,.65f));
                height-=.1f*compress;
                bank=-side*13*hop;
                lean=14*compress-12*hop;
            }
            for(int i=0;i<Beats.Length;i++){
                float at=Beats[i];
                float load=E(at-(Flurry?.24f:.41f),at-.12f)*(1-E(at-.12f,at+.02f));
                float drive=E(at-.13f,at+.03f)*(1-E(at+.03f,at+(Flurry?.18f:.33f)));
                float sign=Flanking?side:(i%2==0?1:-1);
                bool heavy=!Flurry&&i==Beats.Length-1;
                float weight=heavy?1.19f:Flurry?.78f:1;
                if(!Flurry)SpiderStride(t-at,sign,weight,i>0&&at-Beats[i-1]<.45f);
                float recoil=E(at+.04f,at+(Flurry?.13f:.16f))*(1-E(at+.16f,at+(Flurry?.23f:.36f)));
                rebound+=recoil*weight;
                sway+=sign*weight*(.125f*load-.105f*drive+.043f*recoil);
                lean+=-13*load+19*drive;
                turn+=sign*(17*load-21*drive);
                bank+=sign*(9*load-8*drive);
                push+=weight*(.234f*drive-.135f*load);
                height+=weight*(.092f*load-.139f*drive+.064f*recoil);
                if(t>at-.135f&&t<at+.098f){
                    trail|=heavy?3:i%2==0?2:1;
                    weightFX=heavy?1.63f:Flurry?(i==5?1.8f:1.23f):1;
                }
            }
            PoseSpiderBase(new Vector3(sway,height,push),
                new Vector3(lean*.58f-6*rebound,turn*.62f,bank*.89f),blend,hop);
            var chest=hip.Find("Chest");
            chest.localRotation*=Quaternion.Euler(lean-5*rebound,turn,bank);
            patientHead.localRotation*=Quaternion.Euler(-lean*.65f,-turn*.71f,-bank*.65f);
            for(int s=-1;s<=1;s+=2){
                var tip=s<0?leftToe:rightToe;
                var mid=tip.parent;
                var top=mid.parent;
                var foot=transform.InverseTransformPoint(tip.position);
                foot+=new Vector3(-s*.16f,.28f,.27f)*hop;
                for(int i=0;i<Beats.Length;i++){
                    bool doubleStab=spiderMove==SpiderMove.Pierce&&i==2;
                    if(!Pincers&&!Flanking&&!doubleStab&&s!=(i%2==0?1:-1))continue;
                    float at=Beats[i];
                    float lift=E(at-(Flurry?.26f:.43f),at-.12f);
                    float slash=E(at-.15f,at+.085f);
                    float recover=E(at+.08f,at+(Flurry?.23f:.35f));
                    var high=new Vector3(s*(Pincers?1.34f:.66f),doubleStab?1.73f:1.28f,.84f);
                    var low=new Vector3(s*.15f,.53f,1.59f);
                    if(Pincers)low=new Vector3(-s*.41f,.97f+s*.11f,1.35f);
                    if(Flanking){
                        high=new Vector3(s*.42f+side*.8f,1.18f,.91f);
                        low=new Vector3(s*.35f-side*.83f,.79f,1.13f);
                    }
                    var goal=Vector3.Lerp(high,low,slash);
                    goal.z+=Mathf.Sin(slash*Mathf.PI)*.38f;
                    foot=Vector3.Lerp(foot,goal,lift*(1-recover));
                }
                new HororaTumble.Limb(top,mid,tip).Reach(transform,foot,new Vector3(s*.74f,1,-.24f),blend);
                var elbow=(s<0?leftClaw:rightClaw).parent;
                var arm=elbow.parent;
                arm.localRotation*=Quaternion.Euler(-24*hop-1.45f*lean,turn,s*(12*blend+17*hop));
                elbow.localRotation*=Quaternion.Euler(lean*.57f-18*rebound,0,-s*11*hop);
            }
            nest.Swipe(trail,leftToe.position,rightToe.position,weightFX,Flanking?hop:0,Spinneret,transform.forward);
        }
    }
}
