using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // The introduction and the web grab share the same neck hinge and lining.
    sealed class SpiderThroat : System.IDisposable {
        readonly SkinnedMeshRenderer skin;
        readonly Material[] bodyMaterials;
        readonly Material lining;
        readonly int shape;
        readonly Transform skull;
        readonly Vector3 rest, chestRest;
        bool visible;

        internal SpiderThroat(Component monster){
            skin=monster.GetComponent<SkinnedMeshRenderer>();
            bodyMaterials=skin.sharedMaterials;
            shape=skin.sharedMesh.GetBlendShapeIndex("Throat");
            skull=monster.transform.Find("Hip/Chest/Neck/Head");
            rest=skull.localPosition;
            chestRest=skull.parent.parent.localPosition;
            lining=new Material(Resources.Load<Shader>("SpiderThroat")){
                mainTexture=Resources.Load<Texture2D>("SpiderFangs")
            };
        }
        internal void Pose(float stretch,float open){
            // Only rotations are keyed on the chest. Undo the previous bite alignment.
            skull.parent.parent.localPosition=chestRest;
            skull.localPosition=rest+Vector3.up*(.115f*stretch);
            if(visible!=(open>0)){
                visible=open>0;
                skin.sharedMaterials=visible?new[]{bodyMaterials[0],lining}:bodyMaterials;
            }
            skin.SetBlendShapeWeight(shape,100*open);
            lining.SetFloat("_Open",open);
        }
        public void Dispose(){
            if(skull){
                skull.localPosition=rest;
                skull.parent.parent.localPosition=chestRest;
            }
            if(skin){
                skin.SetBlendShapeWeight(shape,0);
                if(visible)skin.sharedMaterials=bodyMaterials;
            }
            Object.Destroy(lining);
        }
    }

    public sealed partial class WardMonster {
        internal void DenMotion(string motion,float rate=1){
            body.enabled=false;
            Play(motion,.09f,true);
            clips[motion].speed=rate;
        }
        // Times are seconds since recognition, rage and the final call. Negative
        // clocks have not started. Each line can be held as long as the player likes.
        internal void DenPose(float cry,float rage,float call){
            if(cry<0&&call<0)return;
            float C(float a,float b)=>BiteRamp(cry,a,b);
            float R(float a,float b)=>BiteRamp(rage,a,b);
            float shout=BiteRamp(call,0,.28f)*(1-BiteRamp(call,.8f,1.28f));
            float release=1-BiteRamp(call,.02f,.38f);
            float ache=C(0,.36f)*(1-R(.21f,.64f));
            float catchBreath=C(.03f,.22f)*(1-C(.22f,.52f));
            float cramp=C(.27f,.61f)*(1-C(.73f,1.58f));
            float gasp=C(.96f,1.13f)*(1-C(1.13f,1.5f));
            float recoil=R(0,.26f)*(1-R(.26f,.55f));
            float arch=R(.28f,.64f)*(1-R(.85f,1.19f));
            float crash=R(.93f,1.21f)*(1-R(1.34f,2.05f));
            float glare=R(1.24f,2.18f)*release;
            float breath=(Sin(cry*4.7f)+.37f*Sin(cry*8.5f))*(ache+glare);
            float strain=Sin(cry*32)*cramp+Sin(rage*38)*arch+Sin(call*35)*shout;

            // The abdomen takes the weight first. Let the front legs catch it at
            // different times, and keep the six other contacts in their idle planes.
            Vector3 a=transform.InverseTransformPoint(leftToe.position),b=transform.InverseTransformPoint(rightToe.position);
            float sink=.104f*ache+.124f*cramp+.094f*recoil+.245f*crash+.086f*glare;
            float sway=-.049f*ache-.077f*cramp+.115f*arch-.081f*crash+.034f*glare;
            float tilt=6*ache+5*cramp-6*arch+11*crash+3*glare-5*shout;
            float weight=Max(C(0,.29f)*(1-BiteRamp(call,.8f,1.28f)),shout);
            PoseSpiderBase(new Vector3(sway,.033f*catchBreath+.06f*arch+.052f*shout-sink+.013f*breath,
                .055f*ache-.094f*arch+.166f*crash+.083f*glare),new Vector3(tilt,-6*ache+7*arch-7*crash,-sway*52),weight);
            void Brace(Transform foot,Vector3 home,int side){
                float lift=side<0?R(.43f,1.15f):R(.65f,1.26f);
                float step=side<0?C(.24f,.64f):C(.62f,.99f);
                float land=side<0?R(1.85f,2.26f):R(1.54f,1.95f);
                float raise=Sin(PI*step)*.092f+Sin(PI*lift)*(side<0?.38f:.25f)+Sin(PI*land)*.067f;
                var goal=home+new Vector3(side*(.085f*step+.112f*lift-.11f*land),raise,.12f*step+.19f*lift-.198f*land);
                var knee=foot.parent;
                new HororaTumble.Limb(knee.parent,knee,foot).Reach(transform,goal,new Vector3(side*.78f,1,-.48f),weight,true);
            }
            Brace(leftToe,a,-1);
            Brace(rightToe,b,1);

            var neck=patientHead.parent;
            var chest=neck.parent;
            chest.localRotation*=Quaternion.Euler(16*ache-12*catchBreath+21*cramp-9*gasp+17*recoil-31*arch+31*crash+19*glare-16*shout+2*breath,
                -12*ache+13*gasp+22*arch-14*crash+9*glare,9*ache+11*cramp-16*arch+9*crash-6*glare);
            neck.localRotation*=Quaternion.Euler(8*ache+9*cramp-11*arch+6*crash-3*glare,7*ache-8*arch,4*ache-6*arch);
            float nod=C(.38f,.74f)*(1-C(.88f,1.52f));
            float snap=R(.45f,.77f)*(1-R(1,1.31f));
            patientHead.localRotation*=Quaternion.Euler(14*nod-10*gasp-9*snap+7*glare-5*shout+2*strain,
                11*ache-18*nod-18*snap-8*glare,10*nod-9*snap+5*glare+2*strain);

            void Gesture(Transform hand,int side){
                var elbow=hand.parent;
                bool left=side<0;
                float clasp=left?C(.12f,.69f)*(1-R(.27f,.66f)):C(.47f,1.06f)*(1-R(.08f,.52f));
                var target=transform.InverseTransformPoint(hand.position);
                // Lift the hand outside the face, with the wrist below the temple.
                var temple=patientHead.TransformPoint(-.173f,.038f,.139f);
                var heart=chest.TransformPoint(.041f,.233f,.185f);
                target=Vector3.Lerp(target,transform.InverseTransformPoint(left?temple:heart),clasp);
                target+=new Vector3(side*.49f,.05f,.92f)*(clasp*(1-clasp));
                float open=left?R(.32f,.79f)*(1-R(.87f,1.24f)):R(.19f,.6f)*(1-R(.81f,1.14f));
                var fling=new Vector3(side*(left?.63f:.55f),left?1.12f:1.54f,left?.87f:.72f);
                target=Vector3.Lerp(target,fling,open);
                target=Vector3.Lerp(target,new Vector3(side*.32f,.186f,1.14f),crash);
                target=Vector3.Lerp(target,new Vector3(side*.29f,left?.61f:.34f,left?1.05f:.89f),glare);
                target=Vector3.Lerp(target,new Vector3(side*.59f,.84f+.12f*side,.9f),shout);
                var pole=new Vector3(side*.74f,-.85f,-.56f);
                new HororaTumble.Limb(elbow.parent,elbow,hand).Reach(transform,target,pole,weight);
                var palm=transform.rotation*Quaternion.Euler(left?-139:-92,left?26:-69,side*13);
                hand.rotation=Quaternion.Slerp(hand.rotation,palm,clasp);
                hand.rotation=Quaternion.Slerp(hand.rotation,transform.rotation*Quaternion.Euler(-52,side*14,0),crash);
            }
            Gesture(leftClaw,-1);
            Gesture(rightClaw,1);
        }
        internal Vector3 Mouth=>patientHead.TransformPoint(0,-.038f,.157f)+Vector3.up*.116f+transform.forward*.045f;
        internal Vector3 SilkOrigin=>Spinneret;
        internal void BeginDenFight(){
            clips["Descend"].speed=clips["AttackWeb"].speed=clips["HitHeavy"].speed=1;
            body.enabled=true;
            lastSeen=tour.player.transform.position;
            Pursuing=true;
            GroundSpider();
            webReady=Time.time+2.2f;
        }
    }

    public sealed partial class HospitalTour {
        bool orthoMap,orthoCaption,orthoPlanPlayed;
        float orthoInk;
        System.Action silkScene;
        [System.NonSerialized] string[] silkChoices;
        Rect silkPanel;
        int silkIndex;
        internal bool mentionedFlyer;

        Transform orthoCabinet;
        HospitalDoor OrthoEntry=>progress.orthopedicsEntry==DoorId.OrthoSouth?orthoSouth:orthoNorth;
        HospitalDoor OrthoExit=>OrthoEntry==orthoNorth?orthoSouth:orthoNorth;
        internal bool FightingSpider=>orthoPlanPlayed&&OrthoExit&&OrthoExit.SilkSealed&&
            (defeatedUpper&(1<<(int)UpperKind.Spider))==0;

        internal void PrepareOrthopedics(Transform parent){
            var room=Instantiate(Resources.Load<GameObject>("Orthopedics"),parent,false);
            orthoCabinet=room.transform.Find("Instrument cabinet");
        }

        IEnumerator PushOrthoCabinet(HospitalDoor door){
            var body=player.transform;
            var home=orthoCabinet.position;
            var end=home;
            end.z=door.transform.position.z;
            var push=(end-home).normalized;
            var face=Quaternion.LookRotation(push);
            var side=orthoCabinet.GetComponentInChildren<MeshRenderer>().bounds.extents.z;
            var atHands=-push*(side+.43f)+Vector3.up*(body.position.y-home.y);
            // Cut from the latch to the far end of the cabinet, hands on the side panel.
            body.SetPositionAndRotation(home+atHands,face);
            var pose=barricade;
            pose.unit=orthoCabinet;
            pose.tall=true;
            pose.gripDepth=side;
            pose.drive=1;
            var grip=home-push*side+Vector3.up*1.24f;
            yield return Shot(.38f,u=>{
                pose.weight=Soft(u);
                FilmShot(grip+Vector3.right*1.42f-push*.68f+Vector3.up*.19f,grip-push*.2f,38);
            });
            FilmSound("Foley/ScopeCabinetBrace",.56f);
            var eye=(home+end)*.5f+new Vector3(3.48f,1.56f,0)-push*1.12f;
            yield return Shot(1.86f,u=>{
                float travel=u-.8f*Sin(2*PI*u)/(2*PI);
                orthoCabinet.position=Vector3.Lerp(home,end,travel);
                body.position=orthoCabinet.position+atHands;
                player.UpdateGait(1.48f*(1-.8f*Cos(2*PI*u)),false);
                FilmShot(eye,orthoCabinet.position+Vector3.up*1.06f-push*.27f,44);
            });
            door.Braced=true;
            Physics.SyncTransforms();
            FilmSound("Foley/WallHitB",.47f);
            var stop=body.position;
            player.UpdateGait(1.42f,false,true);
            yield return Shot(1f,u=>{
                pose.weight=1-Soft(u/.26f);
                body.SetPositionAndRotation(stop+Vector3.right*1.08f*Soft((u-.11f)/.76f)-push*(.26f*Soft(u/.46f)),
                    Quaternion.Slerp(face,Quaternion.LookRotation(Vector3.left),Soft((u-.15f)/.62f)));
                FilmShot(end+Vector3.right*3.32f-push*2.35f+Vector3.up*1.59f,end+Vector3.up*1.06f-push*.32f,42,.82f*Exp(-13*u));
            });
            player.yaw=Quaternion.LookRotation(-push).eulerAngles.y;
            player.pitch=6;
        }

        bool CheckOrthoPlan(){
            if(orthoPlanPlayed||level!=1||progress.checkpoint!=Checkpoint.Orthopedics||
                BlockInput||player.Busy||!Entered||player.hp<=0)return false;
            orthoPlanPlayed=true;
            StartCoroutine(OrthoPlan());
            return true;
        }

        IEnumerator SilkLine(ArrivalDialogue.Scene scene){
            opening.Begin(player,scene);
            while(opening.BlocksInput)yield return null;
        }

        IEnumerator OrthoPlan(){
            const float beat=1.5f;
            InSequence=true;
            try{
                yield return MoveBarricade(BarricadeAction.BlockOrtho);
                yield return new WaitForSeconds(beat);
                yield return SilkLine(ArrivalDialogue.Scene.OrthoArrival);
                yield return new WaitForSeconds(beat);
                orthoMap=true;
                orthoInk=0;
                float distance=0;
                for(int i=4;i<liftRoute.Length;i++)distance+=Vector2.Distance(liftRoute[i-1],liftRoute[i]);
                yield return new WaitForSeconds(beat);
                orthoCaption=true;
                yield return Shot(distance/420,u=>orthoInk=distance*u);
                yield return new WaitForSeconds(1.5f);
                orthoMap=orthoCaption=false;
                yield return SilkLine(ArrivalDialogue.Scene.OrthoHurry);
            }finally{
                orthoMap=orthoCaption=false;
                InSequence=false;
                resumeFrame=Time.frameCount;
            }
        }

        bool TrySilkAmbush(){
            if(level!=1||progress.checkpoint!=Checkpoint.Orthopedics||!orthoPlanPlayed||
                (defeatedUpper&(1<<(int)UpperKind.Spider))!=0)return false;
            foreach(var actor in upperActors){
                if(!actor||!actor.nest||actor.gameObject.activeSelf||actor.nest.Introducing)continue;
                actor.nest.BeginAmbush();
                return true;
            }
            return false;
        }

        IEnumerator SilkChoice(string first,string second){
            var locked=Cursor.lockState;
            bool visible=Cursor.visible;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            silkIndex=0;
            silkChoices=new[]{first,second};
            silkPanel=ChoiceListPanel(silkChoices);
            try{
                yield return new WaitForSecondsRealtime(.18f);
                while(true){
                    var k=UnityEngine.InputSystem.Keyboard.current;
                    var mouse=UnityEngine.InputSystem.Mouse.current;
                    if(mouse!=null){
                        int hover=ChoiceListRow(silkPanel,2,0).Contains(PadPointer())?0:
                            ChoiceListRow(silkPanel,2,1).Contains(PadPointer())?1:-1;
                        bool clicked=mouse.leftButton.wasPressedThisFrame;
                        if(hover>=0&&(clicked||mouse.delta.ReadValue().sqrMagnitude>0))silkIndex=hover;
                        if(clicked&&hover>=0)break;
                    }
                    if(k!=null){
                        if(k.digit1Key.wasPressedThisFrame||k.numpad1Key.wasPressedThisFrame){silkIndex=0;break;}
                        if(k.digit2Key.wasPressedThisFrame||k.numpad2Key.wasPressedThisFrame){silkIndex=1;break;}
                        if(k.upArrowKey.wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame||
                            k.wKey.wasPressedThisFrame||k.sKey.wasPressedThisFrame)silkIndex=1-silkIndex;
                        if(Down(UnityEngine.InputSystem.Key.E)||k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame)break;
                    }
                    yield return null;
                }
                cues.PlayOneShot(padClick,.15f);
            }finally{
                silkChoices=null;
                Cursor.lockState=locked;
                Cursor.visible=visible;
            }
            yield return null;
        }

        internal void PainShot(WardMonster monster,SpiderThroat throat,float cry,float rage,float call){
            monster.DenPose(cry,rage,call);
            float open=Soft(call/.25f)*(1-Soft((call-.85f)/.43f));
            float arch=Soft((rage-.34f)/.32f)*(1-Soft((rage-.83f)/.31f));
            throat.Pose(.88f*open+.16f*arch,open+.23f*arch);
            // Push in for recognition, then open out for the two front-leg catches.
            float close=Soft(cry/1.68f)*(1-Soft(rage/.73f));
            float drop=Soft((rage-.86f)/.41f)*(1-Soft((rage-1.39f)/.84f));
            float stare=Soft((rage-1.51f)/.91f)*(1-Soft(call/.49f));
            var root=monster.transform;
            var eye=new Vector3(.79f-.86f*close-.51f*stare,1.36f-.2f*close-.41f*stare,3.32f-1.02f*close-.85f*stare);
            var aim=new Vector3(.22f-.38f*close,.84f+.18f*close-.18f*drop+.14f*stare+.13f*open,.27f+.39f*close+.34f*stare);
            float impact=Exp(-19*Abs(rage-1.22f));
            FilmShot(root.TransformPoint(eye),root.TransformPoint(aim),46,.26f*open+.57f*impact);
        }

        internal IEnumerator SpiderEntrance(WardMonster monster){
            var nest=monster.nest;
            var hero=player.transform;
            var root=monster.transform;
            var beam=player.flashlight;
            float lens=player.view.fieldOfView,power=beam.intensity;
            bool complete=false;
            InSequence=true;
            player.PrepareForBite();
            var throat=new SpiderThroat(monster);
            try{
                int first=OrthoExit==orthoSouth?nest.SouthIndex:1-nest.SouthIndex;
                var target=nest.Target(first);
                var stand=OrthoExit.transform.position+Vector3.right*1.17f;
                var spot=nest.Center;
                var look=Quaternion.LookRotation(FlatDirection(spot-stand));
                var face=Quaternion.LookRotation(FlatDirection(stand-spot));
                var firing=Quaternion.LookRotation(FlatDirection(spot-target));
                var prior=hero.position;
                var turn=hero.rotation;
                root.SetPositionAndRotation(spot,firing);
                monster.DenMotion("AttackWeb",1.1f);
                player.Animate("Interact",.08f);
                beam.enabled=true;
                beam.intensity=3.5f;
                float recognitionAt=float.PositiveInfinity,rageAt=float.PositiveInfinity,call=-1;
                bool onSpider=false;
                var close=target+new Vector3(2.05f,.18f,-.82f);
                silkScene=()=>{
                    if(onSpider)PainShot(monster,throat,Max(-1,Time.time-recognitionAt),Max(-1,Time.time-rageAt),call);
                };
                yield return Shot(.36f,u=>{
                    hero.SetPositionAndRotation(Vector3.Lerp(prior,stand,Soft(u)),Quaternion.Slerp(turn,Quaternion.LookRotation(Vector3.left),Soft(u)));
                    FilmShot(close,target,50);
                });
                yield return Shot(.92f,u=>{
                    nest.Cast(first,monster.SilkOrigin,.92f*u);
                    FilmShot(close,target,50-6*u,1.55f*Exp(-12*Abs(u-.32f)));
                });
                nest.StopShots();
                monster.DenMotion("Idle");
                player.Flinch();
                var shoulder=stand+new Vector3(.26f,1.64f,-1.37f);
                var across=spot+Vector3.up*1.12f-Vector3.right*.43f;
                yield return Shot(.64f,u=>{
                    hero.rotation=Quaternion.Slerp(Quaternion.LookRotation(Vector3.left),look,Soft(u));
                    root.rotation=Quaternion.Slerp(firing,face,Soft(u));
                    FilmShot(Vector3.Lerp(close,shoulder,Soft(u)),Vector3.Lerp(target,across,Soft(u)),46+13*u);
                });
                player.yaw=look.eulerAngles.y;
                player.Animate("Idle",.12f);
                void Wide(){
                    FilmShot(shoulder,across,53);
                    var source=stand+Vector3.up*1.37f+look*new Vector3(-.22f,0,.42f);
                    beam.transform.SetPositionAndRotation(source,Quaternion.LookRotation(spot+Vector3.up*1.15f-source));
                }
                yield return Shot(.57f,u=>Wide());
                yield return SilkLine(ArrivalDialogue.Scene.SilkProtest);
                yield return SilkChoice("실종자 전단 이야기를 꺼냄","문답무용");
                mentionedFlyer=silkIndex==0;
                if(mentionedFlyer){
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonFlyer);
                    yield return new WaitForSeconds(1);
                    recognitionAt=Time.time;
                    onSpider=true;
                    FilmSound("WardAudio/SpiderImpact",.39f);
                    yield return new WaitForSeconds(1.61f);
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonCry);
                    rageAt=Time.time;
                    FilmSound("WardAudio/SpiderLift",.45f);
                    yield return new WaitForSeconds(1.19f);
                    FilmSound("WardAudio/SpiderLand",.59f);
                    yield return new WaitForSeconds(.96f);
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonRage);
                }
                FilmSound("WardAudio/SpiderRoar",.87f);
                onSpider=true;
                yield return Shot(1.28f,u=>call=1.28f*u);
                onSpider=false;
                throat.Pose(0,0);
                // PrepareForBite hides the held item without clearing its slot.
                if(player.Tool!=1)player.ToggleEquipment(1);
                else player.ShowEquipment(true);
                player.FitToolToHand(1);
                Wide();
                silkScene=()=>player.FitToolToHand(1);
                if(mentionedFlyer)yield return SilkLine(ArrivalDialogue.Scene.SuhyeonResolve);
                else{
                    opening.Begin(player,ArrivalDialogue.Scene.SilkDuel);
                    while(opening.Active&&opening.Line<2)yield return null;
                    windowStance=new WindowStance(player);
                    silkScene=PoseWindowTaunt;
                    float start=Time.time;
                    do{
                        tauntTime=Min(1.36f,Time.time-start);
                        FilmShot(hero.TransformPoint(1.07f,1.24f,1.33f),hero.TransformPoint(0,1.29f,.15f),53);
                        yield return null;
                    }while(opening.BlocksInput||tauntTime<.55f);
                }
                complete=true;
                monster.BeginDenFight();
            }finally{
                silkScene=null;
                tauntTime=-1;
                windowStance=null;
                throat.Dispose();
                if(nest)nest.EndEntrance(complete);
                if(player&&!ending){
                    beam.intensity=power;
                    beam.enabled=player.lightOn;
                    player.view.fieldOfView=lens;
                    player.ShowEquipment(true);
                    player.PlaceCamera(1);
                    resumeFrame=Time.frameCount;
                    InSequence=false;
                }
            }
        }

        static Vector3 FlatDirection(Vector3 delta)=>Vector3.ProjectOnPlane(delta,Vector3.up).normalized;
    }
}
