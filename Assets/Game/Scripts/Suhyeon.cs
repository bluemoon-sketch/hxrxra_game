using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        internal bool SettledSpider=>collapse>=.95f;
        internal float serumPain,serumTime;

        void FoldSpider(){
            float down=SmoothStep(0,1,collapse/.89f);
            float breath=tour.fallenSuhyeon==this?.014f*Sin(Time.time*3.6f):0;
            float pulse=serumPain;
            float side=1-2*BiteRamp(serumTime,.48f,.96f);
            float spasm=pulse*Sin(serumTime*28);
            float arch=pulse*BiteRamp(serumTime,.26f,.7f);
            hip.localPosition=hipRest+new Vector3(side*.083f*pulse,breath+.129f*arch+spasm*.009f-.415f*down,-.076f*arch);
            hip.localRotation=Quaternion.Euler(9*down-8*arch,side*11*pulse,3*down+side*8*pulse);
            var trunk=patientHead.parent.parent;
            trunk.localRotation=Quaternion.Slerp(trunk.localRotation,Quaternion.Euler(38-46*arch,side*19*pulse,-9+side*13*pulse),down);
            patientHead.localRotation=Quaternion.Slerp(patientHead.localRotation,Quaternion.Euler(21-22*arch+4*spasm,14-side*25*pulse,18-17*arch+6*spasm),down);
            // Each tip is a wrist pivot. Keep its original clearance for the fingers
            // and let the knees fold outward as the abdomen drops between them.
            void Plant(Transform tip,int pair,int side){
                var knee=tip.parent;
                var leg=knee.parent;
                var rest=hipRest+leg.localPosition+knee.localPosition+tip.localPosition;
                var spread=new Vector3(side*(pair==2?.30f:.19f),0,(1.5f-pair)*.13f);
                var goal=rest+spread*down+Vector3.up*.012f;
                var pole=new Vector3(side*.46f,1,(1.5f-pair)*.42f);
                var rot=tip.rotation;
                // After the hit clip ends, solve from bind pose to avoid accumulating twist.
                leg.localRotation=knee.localRotation=Quaternion.identity;
                new HororaTumble.Limb(leg,knee,tip).Reach(transform,goal,pole,1);
                tip.rotation=Quaternion.Slerp(rot,transform.rotation,down);
            }
            Plant(leftToe,0,-1);
            Plant(rightToe,0,1);
            for(int i=0;i<supportLegs.Length;i++)
                Plant(supportLegs[i].GetChild(0).GetChild(0),1+i%3,i<3?-1:1);
            void Brace(Transform hand,int side){
                var elbow=hand.parent;
                float reach=side<0?pulse*(1-BiteRamp(serumTime,.51f,.92f)):arch;
                var goal=new Vector3(side*(.31f+.14f*reach),.17f+.32f*reach,1.02f+.11f*reach);
                var rot=hand.rotation;
                float brace=SmoothStep(0,1,collapse/.4f);
                if(brace>=1)elbow.parent.localRotation=elbow.localRotation=Quaternion.identity;
                new HororaTumble.Limb(elbow.parent,elbow,hand).Reach(transform,goal,new Vector3(side,.15f,-.5f),brace);
                hand.rotation=Quaternion.Slerp(rot,transform.rotation*Quaternion.Euler(-65,0,0),brace);
            }
            Brace(leftClaw,-1);
            Brace(rightClaw,1);
            if(tour.fallenSuhyeon!=this)BurnAfterFall(.91f);
        }

        internal void FinishSpider(){
            partitions.FlashAt(Mouth,true);
            collapse=.91f;
        }
    }

    public sealed partial class HospitalTour {
        internal WardMonster fallenSuhyeon;
        Material syringeMaterial,faceMaterial;
        readonly System.Collections.Generic.Dictionary<string,Material> patientSurfaces=new();
        Transform recoveredSuhyeon;
        RecoveryStance recoveryStance;
        AnimationClip suhyeonRecovery;
        float recoveredAt;
        // The last four seconds of WakeAndStand are a seamless breathing loop.
        const float riseTime=7f;
        // Standing mesh measures 1.53 m from sole to crown at import scale.
        const float suhyeonScale=1.155f;
        static readonly Vector3 wakeEye=new(-.32f,1.26f,.31f),wakeAim=new(0,.16f,-.4f);

        // ActorToon.hlsl ramp rows. Keep the prop outside character lighting.
        enum RecoverySurface { Prop=-1, Face=0, Hair=1, Cloth=2, Skin=3, Hand=7 }
        static Material SuhyeonMaterial(string print,RecoverySurface surface){
            var mat=new Material(Resources.Load<Material>("Suhyeon/Recovered"));
            mat.mainTexture=Resources.Load<Texture2D>("Suhyeon/"+print);
            mat.SetFloat("_RampRow",(int)surface);
            return mat;
        }
        void ReleaseSuhyeonMaterials(){
            Destroy(syringeMaterial);
            foreach(var mat in patientSurfaces.Values)Destroy(mat);
            patientSurfaces.Clear();
        }
        Transform syringeDrop;
        void PlaceRecoverySyringe(){
            var desk=endoscopy.transform.Find("Recovery - Observation/DoctorDesk");
            syringeDrop=EmptySyringe(desk);
            // On the aisle side of the desk, between the chart sorter and the nurse's log.
            syringeDrop.localScale/=desk.localScale.x;
            syringeDrop.localRotation=Quaternion.Euler(0,66,90);
            syringeDrop.localPosition=new Vector3(.30f,.7956f,.288f);
            PickupSparkle(syringeDrop,syringeDrop.position+Vector3.up*.024f).transform.localScale*=.55f;
            syringeDrop.gameObject.SetActive(!progress.emptySyringe);
        }

        void FindRecoverySyringe(){
            if(level!=1||progress.emptySyringe||!syringeDrop||!syringeDrop.gameObject.activeInHierarchy)return;
            var from=player.transform.position+Vector3.up*1.32f;
            var to=syringeDrop.position+Vector3.up*.028f;
            if((to-from).sqrMagnitude>1.55f*1.55f)return;
            if(Physics.Linecast(from,to,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.transform!=syringeDrop.parent)return;
            Offer(FocusKind.Syringe,syringeDrop);
        }

        Transform EmptySyringe(Transform parent){
            var model=Instantiate(Resources.Load<GameObject>("Suhyeon/GlassSyringe"),parent,false);
            model.name="Empty syringe";
            if(!syringeMaterial)syringeMaterial=SuhyeonMaterial("SyringePrint",RecoverySurface.Prop);
            foreach(var r in model.GetComponentsInChildren<Renderer>())r.sharedMaterial=syringeMaterial;
            model.transform.localScale=Vector3.one*.089f;
            return model.transform;
        }

        Transform RestoreSuhyeon(Vector3 point,Quaternion turn){
            var human=Instantiate(Resources.Load<GameObject>("Suhyeon/Patient"),floors[1].transform,false);
            human.transform.SetPositionAndRotation(point,turn);
            human.transform.localScale*=suhyeonScale;
            recoveryStance=new RecoveryStance(human.transform);
            var animation=human.GetComponent<Animation>();
            animation.Stop();
            animation.enabled=false;
            suhyeonRecovery=animation.clip;
            suhyeonRecovery.SampleAnimation(human,0);
            foreach(var skin in human.GetComponentsInChildren<SkinnedMeshRenderer>()){
                skin.updateWhenOffscreen=true;
                // Paired parts (e.g. Skin06.L and Skin06.R) share a texture and material.
                var print=skin.name.Split('.')[0];
                if(!patientSurfaces.TryGetValue(print,out var mat)){
                    var surface=print switch{
                        "Skin01"=>RecoverySurface.Face,
                        "Skin02" or "Skin03"=>RecoverySurface.Hair,
                        "Skin07" or "Skin09"=>RecoverySurface.Skin,
                        "Skin08"=>RecoverySurface.Hand,
                        _=>RecoverySurface.Cloth
                    };
                    mat=SuhyeonMaterial(print,surface);
                    patientSurfaces.Add(print,mat);
                }
                skin.sharedMaterial=mat;
            }
            faceMaterial=patientSurfaces["Skin01"];
            return human.transform;
        }

        // The recovery clip ends in a wide, balanced stance. Let her collect her
        // feet one at a time and keep supporting the sore arm through the idle loop.
        sealed class RecoveryStance {
            readonly Transform root,pelvis,spine,chest,head,forearm,wrist,freeHand;
            readonly HororaTumble.Limb leftLeg,rightLeg,leftArm,rightArm;
            readonly SkinnedMeshRenderer gripHand;
            readonly int gripShape;

            internal RecoveryStance(Transform human){
                root=human;
                gripHand=System.Array.Find(human.GetComponentsInChildren<SkinnedMeshRenderer>(),s=>s.name=="Skin08.R");
                gripShape=gripHand?gripHand.sharedMesh.GetBlendShapeIndex("ForearmGrip"):-1;
                var bones=human.GetComponentsInChildren<Transform>();
                Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
                pelvis=Bone("Pelvis");spine=Bone("Spine");chest=Bone("Chest");head=Bone("Head");
                HororaTumble.Limb Leg(string side)=>new(Bone("Thigh."+side),Bone("Shin."+side),Bone("Foot."+side));
                leftLeg=Leg("L");rightLeg=Leg("R");
                forearm=Bone("Forearm.L");wrist=Bone("Wrist.L");freeHand=Bone("Wrist.R");
                leftArm=new HororaTumble.Limb(Bone("UpperArm.L"),forearm,wrist);
                rightArm=new HororaTumble.Limb(Bone("UpperArm.R"),Bone("Forearm.R"),freeHand);
            }

            internal void Pose(float time,float look){
                float Ease(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,time));
                float lean=Ease(5.12f,5.56f),settle=Ease(5.81f,6.26f),hold=Ease(6.05f,6.95f);
                float breath=Sin(2.18f*time)+.32f*Sin(3.7f*time);
                head.rotation=Quaternion.AngleAxis(9*look,root.right)*head.rotation;
                if(gripShape>=0)gripHand.SetBlendShapeWeight(gripShape,100*Ease(6.63f,7.04f));
                if(lean<=0)return;
                var l=leftLeg.FootPosition(root);
                var r=rightLeg.FootPosition(root);
                float weight=.059f*lean-.083f*settle+(.055f+.004f*breath)*hold;
                pelvis.position+=root.TransformVector(weight,-.006f*lean,0);
                pelvis.rotation=Quaternion.AngleAxis(2*hold,root.forward)*pelvis.rotation;
                spine.rotation=Quaternion.AngleAxis(3*hold,root.right)*Quaternion.AngleAxis(-4*hold,root.forward)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(-7*hold,root.up)*chest.rotation;
                head.rotation=Quaternion.AngleAxis(-5*hold,root.right)*Quaternion.AngleAxis(7*hold,root.up)
                    *Quaternion.AngleAxis((4+.6f*breath)*hold,root.forward)*head.rotation;

                void Collect(HororaTumble.Limb leg,Vector3 foot,float phase,int side){
                    foot+=new Vector3(-side*(side<0?.094f:.056f),.116f*(1-phase),side<0?.016f:.007f)*phase;
                    leg.Reach(root,foot,new Vector3(.12f*side,0,1),lean,true);
                }
                Collect(leftLeg,l,Ease(5.48f,5.91f),-1);
                Collect(rightLeg,r,Ease(6.18f,6.57f),1);
                float release=Ease(5.83f,6.66f);
                if(release<=0)return;
                var low=chest.position+root.TransformVector(-.117f,-.328f,.167f);
                leftArm.Reach(root,root.InverseTransformPoint(low),new Vector3(-.53f,-.4f,-1),release);
                var up=(forearm.position-wrist.position).normalized;
                var front=Vector3.ProjectOnPlane(root.forward,up).normalized;
                var across=Vector3.Cross(up,front);
                var catchPoint=Vector3.Lerp(forearm.position,wrist.position,.59f)
                    +root.lossyScale.x*(.078f*across+.044f*front);
                var reach=Vector3.Lerp(freeHand.position,catchPoint,hold)+root.TransformVector(0,.13f,.47f)*(hold*(1-hold));
                rightArm.Reach(root,root.InverseTransformPoint(reach),new Vector3(.67f,-1,-.42f),Ease(5.83f,6.32f));
                // Turn the palm toward the opposite sleeve, sharing the roll with the forearm.
                var axis=freeHand.position-freeHand.parent.position;
                freeHand.parent.rotation=Quaternion.AngleAxis(53*hold,axis)*freeHand.parent.rotation;
                var palm=Quaternion.LookRotation(new Vector3(-.35f,-.04f,-.94f),new Vector3(.91f,.23f,-.35f));
                freeHand.rotation=Quaternion.Slerp(freeHand.rotation,Quaternion.LookRotation(-front,up)*Quaternion.Inverse(palm),hold);
            }
        }

        void SuhyeonIdle(){
            if(!recoveredSuhyeon||!recoveredSuhyeon.gameObject.activeInHierarchy||
               (player.transform.position-recoveredSuhyeon.position).sqrMagnitude>144)return;
            float t=Time.time-recoveredAt;
            suhyeonRecovery.SampleAnimation(recoveredSuhyeon.gameObject,riseTime+Repeat(t,suhyeonRecovery.length-riseTime));
            recoveryStance.Pose(riseTime+t,1);
            faceMaterial.SetFloat("_EyesOpen",Soft(Abs(Repeat(t,4.7f)-2.6f)/.089f));
        }

        IEnumerator WakeSuhyeon(Transform human,Quaternion facing,Rect room){
            var center=human.position;
            var hero=player.transform;
            var start=hero.rotation;
            var turn=Quaternion.LookRotation(FlatDirection(center-hero.position));
            float Space(float sign){
                var side=center+facing*new Vector3(sign*1.94f,0,.85f);
                return Min(Min(side.x-room.xMin,room.xMax-side.x),Min(side.z-room.yMin,room.yMax-side.z));
            }
            // Favour the hand that bears her weight unless the wall would hide it.
            float side=Space(1)>.2f||Space(1)>=Space(-1)?1:-1;
            float glance=0;
            silkScene=()=>head.rotation=Quaternion.AngleAxis(20-31*glance,hero.right)*head.rotation;
            yield return Shot(riseTime,u=>{
                float time=u*riseTime;
                suhyeonRecovery.SampleAnimation(human.gameObject,time);
                float blink=Soft(Abs(time-1.17f)/.115f)*Soft(Abs(time-5.69f)/.094f);
                faceMaterial.SetFloat("_EyesOpen",Soft((time-.24f)/.46f)*blink);
                hero.rotation=Quaternion.Slerp(start,turn,Soft(time/1.4f));
                float sit=Soft((time-.48f)/1.54f);
                float bend=Soft((time-2.94f)/1.04f);
                float rise=Soft((time-3.79f)/1.64f);
                float look=Soft((time-5.14f)/1.55f);
                glance=Soft((time-3.93f)/1.59f);
                recoveryStance.Pose(time,look);
                var eye=Vector3.Lerp(wakeEye,new Vector3(1.34f*side,1.05f,.65f),sit);
                eye+=new Vector3(side*.32f,-.09f,.14f)*bend+Vector3.up*.57f*rise;
                eye=Vector3.Lerp(eye,new Vector3(.42f*side,1.34f,1.12f),look)*suhyeonScale;
                var aim=new Vector3(0,.16f+.42f*sit-.04f*bend+.56f*rise+.227f*look,
                    -.4f+.48f*sit+.35f*bend-.076f*rise)*suhyeonScale;
                var world=center+facing*eye;
                world.x=Clamp(world.x,room.xMin+.18f,room.xMax-.18f);
                world.z=Clamp(world.z,room.yMin+.18f,room.yMax-.18f);
                FilmShot(world,center+facing*aim,39+17*sit-15*look);
            });
            player.yaw=turn.eulerAngles.y;
            recoveredSuhyeon=human;
            recoveredAt=Time.time;
            yield return new WaitForSeconds(.46f);
            // Ease toward Horora's shoulder so Suhyeon's gaze stays readable.
            var midpoint=(center+facing*Vector3.forward*.32f+hero.position)*.5f;
            var across=facing*Vector3.right*side;
            var together=midpoint+Vector3.up*1.41f;
            float span=Clamp(Vector3.Distance(center,hero.position)*1.23f,1.73f,2.42f);
            player.flashlight.intensity=3.45f;
            yield return Shot(1.65f,u=>{
                var camera=together+across*(span+.11f*Soft(u))+facing*Vector3.forward*(.33f+.14f*Soft(u));
                camera.x=Clamp(camera.x,room.xMin+.15f,room.xMax-.15f);
                camera.z=Clamp(camera.z,room.yMin+.15f,room.yMax-.15f);
                FilmShot(camera,together,42);
            });
        }

        void FindSuhyeon(){
            var actor=fallenSuhyeon;
            if(level!=1)return;
            bool recovered=recoveredSuhyeon&&recoveredSuhyeon.gameObject.activeInHierarchy;
            if(!recovered&&(!actor||!actor.SettledSpider||!actor.isActiveAndEnabled))return;
            var p=player.transform.position;
            var point=recovered?recoveredSuhyeon.position+Vector3.up*1.3f:
                Vector3.Lerp(actor.transform.position,actor.Mouth,.52f);
            if((point-p).sqrMagnitude>2.35f*2.35f||Vector3.Dot(FlatDirection(point-p),player.view.transform.forward)<.22f||
               Physics.Linecast(p+Vector3.up*1.3f,point,1,QueryTriggerInteraction.Ignore))return;
            focus=recovered?new Focus{kind=FocusKind.Suhyeon,root=recoveredSuhyeon}:
                new Focus{kind=FocusKind.Suhyeon,root=actor.transform,mesh=actor.GetComponent<SkinnedMeshRenderer>()};
            showAim=true;
            canOpen=canClose=false;
        }

        IEnumerator DecideSuhyeon(){
            InSequence=true;
            var actor=fallenSuhyeon;
            var hero=player.transform;
            var beam=player.flashlight;
            float power=beam.intensity,lens=player.view.fieldOfView;
            bool canInject=progress.ponyeoBloodSample&&progress.emptySyringe;
            try{
                player.StopLocomotion();
                yield return canInject?SilkChoice("포녀의 혈청을 주입한다","깨살"):SilkChoice("깨살","그만둔다");
                if(!canInject&&silkIndex==1)yield break;
                bool restore=canInject&&silkIndex==0;
                var point=actor.Mouth+Vector3.up*.065f;
                if(restore){
                    var shoulder=actor.transform.right;
                    float near=Vector3.Dot(hero.position-point,shoulder)>=0?1:-1;
                    point+=shoulder*(near*.15f)-actor.transform.forward*.27f+Vector3.up*.07f;
                }
                var dir=FlatDirection(point-hero.position);
                var side=Vector3.Cross(Vector3.up,dir);
                var pose=new HororaTumble(player);
                var start=hero.rotation;
                var end=Quaternion.LookRotation(dir);
                player.PrepareForBite();
                beam.enabled=true;
                beam.intensity=1.8f;
                yield return Shot(.32f,u=>hero.rotation=Quaternion.Slerp(start,end,Soft(u)));
                player.yaw=end.eulerAngles.y;
                float gap=Vector3.ProjectOnPlane(point-hero.position,Vector3.up).magnitude;
                float distance=restore?.79f:1.02f;
                if(gap>distance){
                    var motor=player.GetComponent<CharacterController>();
                    player.UpdateGait(1.65f,false);
                    yield return Shot((gap-distance)/1.65f,u=>{
                        motor.Move(dir*Min(Time.deltaTime*1.65f,Max(0,Vector3.Dot(point-hero.position,dir)-distance)));
                        player.PlaceCamera(Time.deltaTime);
                    });
                    player.Animate("Idle",.06f);
                }
                Vector3 eye=hero.position+side*1.45f+Vector3.up*1.42f-dir*.22f;
                var focusPoint=Vector3.Lerp(point,hero.position+Vector3.up*1.26f,.41f);
                if(restore){
                    // Follow the wrist in world space so the skeleton's import scale is not inherited.
                    var syringe=EmptySyringe(floors[1].transform);
                    try{
                        float reach=0;
                        var tip=syringe.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.max.z*syringe.localScale.z;
                        silkScene=()=>{
                            const float grip=.054f;
                            pose.GrabFloorKey(point,reach,tip+grip);
                            var fingers=(index.position+little.position)*.5f-hand.position;
                            var axis=Vector3.Slerp(fingers.normalized,(point-hand.position).normalized,reach);
                            hand.rotation=Quaternion.FromToRotation(fingers,axis)*hand.rotation;
                            for(int i=0;i<player.gripJoints.Length;i++){
                                var joint=player.gripJoints[i];
                                joint.localRotation=Quaternion.Slerp(joint.localRotation,player.closedGrip[i],.78f);
                            }
                            syringe.SetPositionAndRotation(hand.position+axis*grip,Quaternion.LookRotation(axis,side));
                            FilmShot(eye,focusPoint,48-7*reach);
                        };
                        yield return Shot(1.36f,u=>{
                            reach=Soft(u/.43f)*(1-Soft((u-.7f)/.3f));
                            syringeMaterial.SetFloat("_Plunger",Soft((u-.43f)/.27f));
                        });
                    }finally{
                        silkScene=null;
                        if(syringe)Destroy(syringe.gameObject);
                        syringeMaterial.SetFloat("_Plunger",0);
                    }
                    yield return HumanReturn(actor);
                    fallenSuhyeon=null;
                }else{
                    if(player.Tool!=1)player.ToggleEquipment(1);
                    player.ShowEquipment(true);
                    player.BeginBedStrike();
                    float swing=0;
                    silkScene=()=>{
                        float hit=Soft((swing-.38f)/.19f);
                        float raise=Soft(swing/.34f);
                        float relax=1-Soft((swing-.72f)/.28f);
                        pose.GrabFloorKey(point-dir*.52f,.59f*hit*relax);
                        var wind=hero.TransformPoint(.19f,1.78f,.15f);
                        var finish=point-dir*.54f+Vector3.up*.26f;
                        var wrist=Vector3.Lerp(wind,finish,hit);
                        // Carry the grip around the shoulder on the way up and down.
                        float lift=raise*relax;
                        var goal=Vector3.Lerp(hand.position,wrist,lift);
                        if(player.InLayeredSleeves)goal+=(side*.092f+dir*.055f)*Sin(PI*lift);
                        PoseRightArm(goal,hand.rotation,side-dir*.35f);
                        DirectBar(Vector3.Lerp(new Vector3(.12f,1,-.3f),new Vector3(0,-.49f,1),hit),raise*relax);
                        player.DrawBedImpact();
                        FilmShot(eye,focusPoint+Vector3.up*(.19f*raise*(1-hit)),60,2*Exp(-29*Abs(swing-.57f)));
                    };
                    yield return Shot(.76f,u=>{
                        swing=u*.57f;
                        player.SwingBedStrike(.76f*(1-u));
                    });
                    player.BedImpact(point,Vector3.up);
                    actor.FinishSpider();
                    fallenSuhyeon=null;
                    yield return Shot(.63f,u=>swing=.57f+u*.43f);
                }
            }finally{
                silkScene=null;
                if(player&&!ending){
                    player.ShowEquipment(true);
                    beam.enabled=player.lightOn;
                    beam.intensity=power;
                    player.view.fieldOfView=lens;
                    player.PlaceCamera(1);
                    InSequence=false;
                    resumeFrame=Time.frameCount;
                }
            }
        }

        IEnumerator HumanReturn(WardMonster actor){
            var center=actor.transform.position;
            var room=Orthopedics(out _);
            // Leave space behind the shoulders while she is lying down.
            Vector3 FloorSpot(Vector3 p)=>new(Clamp(p.x,room.xMin+1.05f,room.xMax-1.05f),.012f,
                Clamp(p.z,room.yMin+1.05f,room.yMax-1.05f));
            var spot=FloorSpot(center);
            var hero=player.transform.position;
            // The defeated actor has no collider. Even if the player stood right on it,
            // leave enough space for both legs and a clear view of her face.
            if((spot-hero).sqrMagnitude<1.35f*1.35f){
                var axis=FlatDirection(spot-hero);
                if(axis==Vector3.zero)axis=player.transform.forward;
                for(int i=0;i<12;i++){
                    int step=(i+1)/2;
                    var dir=Quaternion.Euler(0,(i%2==0?30:-30)*step,0)*axis;
                    var next=FloorSpot(hero+dir*1.4f);
                    if((next-hero).sqrMagnitude<1.35f*1.35f)continue;
                    spot=next;
                    break;
                }
            }
            var facing=Quaternion.LookRotation(FlatDirection(hero-spot));
            var skin=actor.GetComponent<SkinnedMeshRenderer>();
            var shell=skin.sharedMaterial;
            var core=center+Vector3.up*.49f;
            var burst=Vector3.Lerp(core,spot+Vector3.up*.28f,.46f);
            var pulse=new GameObject("Serum light").AddComponent<Light>();
            pulse.range=2.75f;
            pulse.color=new Color(1,.59f,.43f);
            var dust=new Material(Resources.Load<Shader>("Suhyeon/SerumDust"));
            GraphicsBuffer points=null;
            Transform human=null;
            void Glow(float strength){
                if(!human)return;
                foreach(var mat in patientSurfaces.Values)mat.SetFloat("_Afterglow",strength);
            }
            try{
                // Sample the pose once. Fragments use the same world-space erosion field
                // as the shadow, depth and lit passes on the spider.
                const int count=1850;
                var baked=new Mesh();
                skin.BakeMesh(baked);
                var vertices=baked.vertices;
                Destroy(baked);
                var seeds=new Vector3[count];
                var random=new System.Random(8417);
                var matrix=skin.transform.localToWorldMatrix;
                for(int i=0;i<count;i++)seeds[i]=matrix.MultiplyPoint3x4(vertices[random.Next(vertices.Length)]);
                points=new GraphicsBuffer(GraphicsBuffer.Target.Structured,count,12);
                points.SetData(seeds);
                dust.SetBuffer("_Surface",points);
                var draw=new RenderParams(dust){worldBounds=new Bounds(burst,Vector3.one*8),layer=actor.gameObject.layer};
                var start=Vector3.Lerp(actor.Mouth,core,.32f);
                Vector3 InRoom(Vector3 p)=>new(Clamp(p.x,room.xMin+.16f,room.xMax-.16f),p.y,
                    Clamp(p.z,room.yMin+.16f,room.yMax-.16f));
                var left=core+facing*new Vector3(-1.92f,0,.55f);
                var right=core+facing*new Vector3(1.92f,0,.55f);
                float side=(InRoom(right)-right).sqrMagnitude<=(InRoom(left)-left).sqrMagnitude?1:-1;
                var torch=player.flashlight;
                bool crack=false,unravel=false,gasp=false;
                FilmSound("WardAudio/SpiderRoar",.54f);
                float flinch=0;
                silkScene=()=>head.rotation=Quaternion.AngleAxis(20-23*flinch,player.transform.right)*head.rotation;
                yield return Shot(4.56f,u=>{
                    float t=u*4.56f;
                    float first=Exp(-Abs(t-.31f)*8),second=Exp(-Abs(t-1.07f)*7);
                    float flash=Exp(-Abs(t-2.19f)*8.5f);
                    flinch=Soft((t-1.95f)/.26f)*(1-Soft((t-2.26f)/.52f));
                    float pull=Soft(t/1.96f),settle=Soft((t-2.19f)/2.37f);
                    if(!crack&&t>=.86f){crack=true;FilmSound("WardAudio/SpiderCrack",.54f);}
                    if(!unravel&&t>=1.78f){unravel=true;FilmSound("WardAudio/SpiderAsh",.56f);}
                    if(!gasp&&t>=4.36f){gasp=true;FilmSound("PatientEscape/Gasp",.23f);}
                    actor.serumTime=t;
                    actor.serumPain=(.46f*first+.53f*second+.65f*Soft(t/1.23f))*(1-Soft((t-1.15f)/.72f));
                    var field=new Vector4(core.x,core.y,core.z,t);
                    shell.SetVector("_Serum",field);
                    if(t>=2.19f&&!human)human=RestoreSuhyeon(spot,facing);
                    if(t>=2.97f&&actor.gameObject.activeSelf)actor.gameObject.SetActive(false);
                    Glow(1-Soft((t-2.19f)/1.23f));
                    dust.SetVector("_Serum",field);
                    Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*(count+1));
                    pulse.transform.position=Vector3.Lerp(start+Vector3.up*.24f,burst+Vector3.up*.42f,pull);
                    pulse.color=Color.Lerp(new Color(1,.24f,.16f),new Color(1,.76f,.53f),pull);
                    pulse.intensity=(.29f*first+.62f*second+.41f*pull+flash*3.1f)*(1-settle);
                    torch.intensity=Lerp(1.8f,.62f,pull)+1.18f*settle;
                    // Pull off the shuddering face. Match the change of angle to the flash,
                    // then drift down the length of the body into the first waking shot.
                    Vector3 eye,aim;
                    float fov;
                    if(t<2.19f){
                        eye=Vector3.Lerp(start+facing*new Vector3(side*.89f,.18f,.67f),
                            core+facing*new Vector3(side*2.14f,1.14f,-.13f),pull);
                        aim=Vector3.Lerp(start,burst,pull);
                        fov=42+12*pull;
                    }else{
                        eye=spot+facing*Vector3.Lerp(new Vector3(-.9f*side,2.07f,.08f),wakeEye*suhyeonScale,settle);
                        aim=spot+facing*Vector3.Lerp(new Vector3(0,.18f,0),wakeAim*suhyeonScale,settle);
                        fov=Lerp(47,39,settle);
                    }
                    FilmShot(InRoom(eye),aim,fov,.46f*(first+second)+.63f*flash);
                });
            }finally{
                if(shell)shell.SetVector("_Serum",Vector4.zero);
                if(actor)actor.serumTime=actor.serumPain=0;
                Glow(0);
                points?.Dispose();
                Destroy(dust);
                Destroy(pulse.gameObject);
            }
            yield return WakeSuhyeon(human,facing,room);
        }
    }
}
