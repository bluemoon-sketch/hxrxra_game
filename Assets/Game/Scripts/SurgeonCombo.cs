using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Reuse the baked contact poses. A new tool starts winding up during the
        // previous tool's follow-through, without restarting the attack voice.
        static readonly string[] chargeCuts={"AttackScalpel","AttackForceps","AttackHeavySaw","AttackScalpel","AttackHeavyCross"};
        static readonly string[] counterCuts={"AttackScalpel","AttackHeavySaw","AttackScalpel"};
        static readonly string[] huntCuts={"AttackForceps","AttackScalpel","AttackForceps","AttackHeavySaw","AttackSawReturn"};
        static readonly float[] huntTimes={.43f,.81f,1.19f,1.85f,2.54f};
        const float ChargeReach=1.62f,ChargeTravel=3.96f,ChargeWidth=.89f;
        const float CounterReach=1.36f,ChargeWindup=.36f;
        static readonly float CounterCos=Mathf.Cos(68*Mathf.Deg2Rad);
        string[] surgeonChain;
        int cutIndex;
        float nextCharge,nextCounter,nextHunt,chargeLimit,strideTravel;
        bool Hunting=>surgeonChain==huntCuts;
        bool WideCut=>Hunting&&cutIndex>=3;
        float ArcReach=>Hunting?(WideCut?2.23f:1.67f):CounterReach;
        float ArcCos=>Hunting?Mathf.Cos((WideCut?78:31)*Mathf.Deg2Rad):CounterCos;
        float CutAt(int index)=>Hunting?huntTimes[index]:FirstCut+index*CutInterval;
        AnimationState surgeonStride;
        bool RushingSurgeon=>surgeonChain==chargeCuts;
        float FirstCut=>RushingSurgeon?.55f:.23f;
        float CutInterval=>RushingSurgeon?.22f:.19f;

        bool TrySurgeonCombo(Vector3 delta){
            float distance=delta.magnitude;
            bool rush=distance>=2.28f;
            bool hunt=!rush&&distance>CounterReach;
            if(cooldown>0||recover>0||tour.BlockMonsters||tour.Hidden||tour.player.hp<=0||
               (rush?distance>ChargeTravel+ChargeReach||Time.time<nextCharge:
                     hunt?Time.time<nextHunt:Time.time<nextCounter)||
               Vector3.Dot(transform.forward,delta.normalized)<(rush?.985f:.55f)||
               !Clear(tour.player.transform.position,.73f)||!tour.SoundPathOpen(transform.position))return false;

            strikeOrigin=transform.position;
            strikeForward=rush?delta.normalized:transform.forward;
            transform.rotation=Quaternion.LookRotation(strikeForward);
            if(rush){
                chargeLimit=ChargeTravel+ChargeReach;
                if(Physics.Raycast(strikeOrigin+Vector3.up*.73f,strikeForward,out var hit,
                                   chargeLimit,1,QueryTriggerInteraction.Ignore))chargeLimit=hit.distance;
                nextCharge=Time.time+7;
            }else if(hunt){
                nextHunt=Time.time+8;
                if(!clips.GetClip("AttackSawReturn"))clips.AddClip(clips.GetClip("AttackHeavySaw"),"AttackSawReturn");
            }else nextCounter=Time.time+4.2f;
            surgeonChain=rush?chargeCuts:hunt?huntCuts:counterCuts;
            strideTravel=0;
            cutIndex=0;
            attacking=true;
            contact=false;
            attackTime=0;
            Play(surgeonChain[0],.055f,true);
            // The same floor shader and projection as the Warden, without its impact pass.
            if(!warning)warning=new Material(Resources.Load<Shader>("WardenWarning"));
            var floor=strikeOrigin;
            floor.y+=.055f;
            warning.SetTexture("_Clearance",Texture2D.whiteTexture);
            warning.SetVector("_Origin",floor);
            warning.SetVector("_Forward",strikeForward);
            warning.SetVector("_Zone",new Vector4(CounterReach,ChargeWidth,rush?chargeLimit:1,rush?1:0));
            warning.SetFloat("_SwipeCos",rush?-1:CounterCos);
            warning.SetFloat("_ImpactTime",-1);
            RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            RenderPipelineManager.beginCameraRendering+=DrawSurgeonWarning;
            return true;
        }

        void DrawSurgeonWarning(ScriptableRenderContext context,Camera camera){
            if(!attacking||HP<=0||surgeonChain==null||!warning||camera!=tour.player.view||tour.MonsterSequence)return;
            if(cutIndex>=surgeonChain.Length)return;
            if(Hunting){
                float start=cutIndex==0?0:CutAt(cutIndex-1)+.075f;
                if(attackTime<start)return;
                warning.SetVector("_Origin",transform.position+Vector3.up*.055f);
                warning.SetVector("_Forward",transform.forward);
                warning.SetVector("_Zone",new Vector4(ArcReach,1,1,0));
                warning.SetFloat("_SwipeCos",ArcCos);
                warning.SetFloat("_Progress",Mathf.InverseLerp(start,CutAt(cutIndex),attackTime));
            }else warning.SetFloat("_Progress",Mathf.Clamp01(attackTime/(RushingSurgeon?ChargeWindup:FirstCut)));
            var draw=new RenderParams(warning){
                camera=tour.player.view,worldBounds=new Bounds(strikeOrigin,Vector3.one*13),receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
        }

        void MoveSurgeon(float from,float to){
            if(Hunting&&cutIndex<huntTimes.Length){
                var d=Flat(tour.player.transform.position-transform.position);
                float dt=Mathf.Max(0,Mathf.Min(CutAt(cutIndex)-(WideCut?.19f:.095f),to)-from);
                if(dt>0&&d.sqrMagnitude>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),(WideCut?115:160)*dt);
                strikeForward=transform.forward;
                var before=transform.position;
                if(Vector3.Dot(strikeForward,d)>.98f)
                    body.Move(strikeForward*Mathf.Min(dt*.88f,d.magnitude-.98f));
                Stride(Flat(transform.position-before).magnitude,to-from);
                return;
            }
            if(!RushingSurgeon||to<=ChargeWindup)return;
            float Travel(float t)=>t<FirstCut?1.1f*Mathf.InverseLerp(ChargeWindup,FirstCut,t):
                Mathf.Lerp(1.1f,ChargeTravel,(t-FirstCut)/((chargeCuts.Length-1)*CutInterval));
            float step=Travel(to)-Travel(from);
            if(step<=0)return;
            // Keep the original line even if the player sidesteps. Don't slide along a wall.
            float along=Vector3.Dot(transform.position-strikeOrigin,strikeForward);
            var delta=Flat(tour.player.transform.position-transform.position);
            float ahead=Vector3.Dot(delta,strikeForward);
            step=Mathf.Min(step,chargeLimit-ChargeReach-along);
            if(ahead>=0&&Mathf.Abs(Vector3.Dot(delta,transform.right))<=ChargeWidth)
                step=Mathf.Min(step,ahead-.87f);
            var start=transform.position;
            if(step>0)body.Move(strikeForward*step);
            float moved=Vector3.Dot(transform.position-start,strikeForward);
            if(moved<step*.65f)chargeLimit=along+moved+ChargeReach;
            Stride(moved,to-from);
        }

        void Stride(float moved,float dt){
            strideTravel+=moved;
            if(surgeonStride==null){
                clips.AddClip(clips.GetClip("Walk"),"SurgeonStride");
                surgeonStride=clips["SurgeonStride"];
                surgeonStride.layer=1;
                surgeonStride.speed=0;
                surgeonStride.weight=0;
                surgeonStride.AddMixingTransform(hip.Find("LegR0"));
                surgeonStride.AddMixingTransform(hip.Find("LegL0"));
            }
            surgeonStride.enabled=true;
            surgeonStride.normalizedTime=Mathf.Repeat(strideTravel/(Hunting?.92f:1.48f),1);
            surgeonStride.weight=Mathf.MoveTowards(surgeonStride.weight,moved>.0001f?1:0,dt*13);
        }

        void SurgeonContact(){
            var player=tour.player;
            var target=player.transform.position;
            var d=Flat(target-transform.position);
            float forward=Vector3.Dot(d,strikeForward);
            if(RushingSurgeon){
                if(forward<0||forward>ChargeReach||Mathf.Abs(Vector3.Dot(d,transform.right))>ChargeWidth||
                   Vector3.Dot(target-strikeOrigin,strikeForward)>chargeLimit)return;
            }else if(d.magnitude>ArcReach||forward<ArcCos*d.magnitude)return;
            if(Mathf.Abs(target.y-transform.position.y)>1.05f||!Clear(target,.73f)||
               !Clear(target,player.Crouched?.75f:1.06f)||!tour.SoundPathOpen(transform.position))return;
            // Only the finisher locks movement. Every cut can be dodged independently.
            bool last=cutIndex==surgeonChain.Length-1;
            if(player.ComboImpact(this,contactSound,RushingSurgeon?20:WideCut?18:10,last))contact=true;
        }

        void PoseSawSweep(){
            if(!Hunting||!attacking||attackTime<1.31f)return;
            float t=attackTime-(attackTime<2.19f?huntTimes[3]:huntTimes[4]);
            float sign=attackTime<2.19f?1:-1;
            float weight=Mathf.SmoothStep(0,1,(t+.51f)/.24f)*(1-Mathf.SmoothStep(0,1,(t-.17f)/.15f));
            float yaw=sign*weight*Mathf.Lerp(68,-68,Mathf.SmoothStep(0,1,(t+.15f)/.3f));
            var shoulder=hip.Find("Chest/AuxR");
            shoulder.rotation=Quaternion.AngleAxis(yaw,Vector3.up)*shoulder.rotation;
        }

        void AdvanceSurgeonCombo(float dt){
            float from=attackTime;
            attackTime+=dt;
            // Split long frames at each impact so a hitch never skips or duplicates a cut.
            while(cutIndex<surgeonChain.Length){
                float at=CutAt(cutIndex);
                if(attackTime<at)break;
                MoveSurgeon(from,at);
                from=at;
                SurgeonContact();
                ++cutIndex;
            }
            MoveSurgeon(from,attackTime);
            float last=CutAt(surgeonChain.Length-1);
            if(attackTime>=last&&surgeonStride!=null)surgeonStride.weight=Mathf.MoveTowards(surgeonStride.weight,0,dt*9);
            float warningEnd=Hunting?last:RushingSurgeon?ChargeWindup:FirstCut;
            if(attackTime>=warningEnd&&attackTime-dt<warningEnd)
                RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            if(attackTime>=last+.32f){
                attacking=false;
                cooldown=RushingSurgeon?1.05f:.82f;
                surgeonChain=null;
                Play("Idle",.09f);
                return;
            }
            int beat=0;
            while(beat<surgeonChain.Length-1&&attackTime>=CutAt(beat)+.073f)beat++;
            string clip=surgeonChain[beat];
            if(Motion!=clip){
                Motion=clip;
                clips.CrossFade(clip,.067f);
            }
            float t=attackTime-CutAt(beat);
            float wind=beat==0?CutAt(0):CutAt(beat)-CutAt(beat-1)-.073f;
            clips[clip].normalizedTime=t<0?
                Mathf.Lerp(beat==0?.04f:.25f,.49f,1+t/wind):
                Mathf.Lerp(.49f,.96f,t/.32f);
        }
    }

    public partial class HororaPlayer {
        internal bool ComboImpact(WardMonster source,AudioClip sound,float damage,bool last){
            if(Dodging||Time.time<staggerUntil||tour.BlockMonsters||tour.Hidden||hp<=0)return false;
            WardDamage(sound,damage);
            if(last&&hp>0)WardRecoil(source.transform.position,.32f);
            return true;
        }
    }
}
