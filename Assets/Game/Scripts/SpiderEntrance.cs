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
        internal void DenPose(float hold,float roar,float time){
            // Fold the long neck over the forelegs.
            var right=transform.right;
            var trunk=patientHead.parent.parent;
            trunk.rotation=Quaternion.AngleAxis(53*hold-21*roar,right)*trunk.rotation;
            patientHead.rotation=Quaternion.AngleAxis(-17*hold+roar*(-11+5*Sin(time*27)),right)*patientHead.rotation;
            hip.localPosition=hipRest+Vector3.up*(-.21f*hold+.075f*roar);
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
        bool orthoMap,orthoPlanPlayed;
        float orthoInk;
        System.Action silkScene;
        [System.NonSerialized] string[] silkChoices;
        Rect silkPanel;
        int silkIndex;
        internal bool mentionedFlyer;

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
            InSequence=true;
            try{
                yield return SilkLine(ArrivalDialogue.Scene.OrthoArrival);
                orthoMap=true;
                orthoInk=0;
                float distance=0;
                for(int i=4;i<liftRoute.Length;i++)distance+=Vector2.Distance(liftRoute[i-1],liftRoute[i]);
                yield return new WaitForSeconds(.45f);
                yield return Shot(distance/420,u=>orthoInk=distance*u);
                yield return new WaitForSeconds(1.5f);
                orthoMap=false;
                yield return SilkLine(ArrivalDialogue.Scene.OrthoHurry);
            }finally{
                orthoMap=false;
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
                int first=nest.SouthIndex;
                var target=nest.Target(first);
                var other=nest.Target(1-first);
                var stand=orthoSouth.transform.position+Vector3.right*1.17f;
                var spot=nest.Center;
                var look=Quaternion.LookRotation(FlatDirection(spot-stand));
                var face=Quaternion.LookRotation(FlatDirection(stand-spot));
                Quaternion FireAt(Vector3 door)=>Quaternion.LookRotation(FlatDirection(spot-door));
                var prior=hero.position;
                var turn=hero.rotation;
                root.SetPositionAndRotation(spot,FireAt(target));
                monster.DenMotion("AttackWeb",1.1f);
                player.Animate("Interact",.08f);
                beam.enabled=true;
                beam.intensity=3.5f;
                float shake=0,ache=0,scream=0,faceDistance=0;
                var close=target+new Vector3(2.05f,.18f,-.82f);
                silkScene=()=>{
                    monster.DenPose(ache,scream,Time.time);
                    throat.Pose(.88f*scream,scream);
                    // Track the head through the flinch-to-idle blend while the dialogue waits for input.
                    if(faceDistance>0)CloseUp(faceDistance);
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
                player.Flinch();
                var shoulder=stand+new Vector3(.26f,1.64f,-1.37f);
                var across=spot+Vector3.up*1.12f-Vector3.right*.43f;
                yield return Shot(.64f,u=>{
                    hero.rotation=Quaternion.Slerp(Quaternion.LookRotation(Vector3.left),look,Soft(u));
                    root.rotation=Quaternion.Slerp(FireAt(target),FireAt(other),Soft(u));
                    FilmShot(Vector3.Lerp(close,shoulder,Soft(u)),Vector3.Lerp(target,across,Soft(u)),46+13*u);
                });
                player.yaw=look.eulerAngles.y;
                player.Animate("Idle",.12f);
                monster.DenMotion("AttackWeb",1.18f);
                yield return Shot(1.55f,u=>{
                    float age=1.55f*u-.44f;
                    if(age>=0)nest.Cast(1-first,monster.SilkOrigin,age);
                    float pan=Soft((age+.12f)/.6f);
                    var eye=Vector3.Lerp(spot+new Vector3(1.32f,1.43f,-1.8f),other+new Vector3(2.55f,.19f,-.92f),pan);
                    FilmShot(eye,Vector3.Lerp(monster.SilkOrigin,other,pan),58,Exp(-15*Abs(age-.29f)));
                });
                nest.StopShots();
                monster.DenMotion("Idle");
                void Wide(){
                    FilmShot(shoulder,across,53);
                    var source=stand+Vector3.up*1.37f+look*new Vector3(-.22f,0,.42f);
                    beam.transform.SetPositionAndRotation(source,Quaternion.LookRotation(spot+Vector3.up*1.15f-source));
                }
                yield return Shot(.57f,u=>{root.rotation=Quaternion.Slerp(FireAt(other),face,Soft(u));Wide();});
                yield return SilkLine(ArrivalDialogue.Scene.SilkProtest);
                yield return SilkChoice("실종자 전단 이야기를 꺼냄","문답무용");
                mentionedFlyer=silkIndex==0;
                void CloseUp(float dist){
                    var mouth=monster.Mouth;
                    var eye=mouth+root.forward*dist+root.right*.19f+Vector3.up*.08f;
                    FilmShot(eye,mouth-Vector3.up*.035f,45,shake);
                }
                IEnumerator Writhe(float amount){
                    monster.DenMotion("HitHeavy",.84f);
                    FilmSound("WardAudio/SpiderImpact",.42f);
                    yield return Shot(1.16f,u=>{
                        ache=amount*Sin(PI*u)*(.77f+.21f*Sin(22*u));
                        shake=ache*.81f;
                        faceDistance=1.25f-.21f*u;
                    });
                    ache=shake=0;
                    monster.DenMotion("Idle");
                    faceDistance=1.04f;
                }
                if(mentionedFlyer){
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonFlyer);
                    yield return new WaitForSeconds(1);
                    yield return Writhe(.7f);
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonCry);
                    yield return Writhe(1);
                    yield return SilkLine(ArrivalDialogue.Scene.SuhyeonRage);
                }
                FilmSound("WardAudio/SpiderRoar",.87f);
                yield return Shot(1.28f,u=>{
                    scream=Soft(u/.2f)*(1-Soft((u-.66f)/.34f));
                    shake=scream*1.45f;
                    faceDistance=1.23f-.45f*scream;
                });
                faceDistance=scream=shake=0;
                Wide();
                if(mentionedFlyer)yield return SilkLine(ArrivalDialogue.Scene.SuhyeonResolve);
                else{
                    opening.Begin(player,ArrivalDialogue.Scene.SilkDuel);
                    while(opening.Active&&opening.Line<2)yield return null;
                    if(player.Tool!=1)player.ToggleEquipment(1);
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
