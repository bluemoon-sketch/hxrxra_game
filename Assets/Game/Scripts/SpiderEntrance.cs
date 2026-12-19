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

        internal SpiderThroat(WardMonster monster){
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
            hip.position+=Vector3.up*(-.21f*hold+.075f*roar);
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
        SpiderIntro spiderIntro;
        internal IEnumerator SpiderEntrance(WardMonster monster){
            var nest=monster.nest;
            InSequence=true;
            player.PrepareForBite();
            float lens=player.view.fieldOfView;
            bool complete=false;
            try{
                var scene=spiderIntro=new SpiderIntro(this,monster);
                while(scene.time<12.95f&&level==1&&!ending&&player.hp>0&&monster&&monster.isActiveAndEnabled){
                    scene.Tick(Time.deltaTime);
                    yield return null;
                }
                complete=level==1&&!ending&&player.hp>0&&monster&&monster.isActiveAndEnabled;
                if(complete)monster.BeginDenFight();
            }finally{
                spiderIntro?.Dispose();
                spiderIntro=null;
                if(nest)nest.EndEntrance(complete);
                if(player&&player.view){
                    player.view.fieldOfView=lens;
                    if(!ending){
                        InSequence=false;
                        player.ShowEquipment(true);
                        player.flashlight.enabled=player.lightOn;
                        player.PlaceCamera(1);
                    }
                }
            }
        }

        sealed class SpiderIntro {
            readonly HospitalTour tour;
            readonly WardMonster monster;
            readonly SpiderNest nest;
            readonly HororaPlayer hero;
            readonly HororaTumble reaction;
            readonly SpiderAcid acid;
            readonly Camera camera;
            readonly SpiderThroat throat;
            readonly Light fill;
            readonly Vector3 stand,axis,side,impact,retreat,stain;
            readonly Quaternion facing;
            readonly int first;
            readonly AudioClip land,hiss,roar,shove;
            internal float time;
            internal SpiderIntro(HospitalTour owner,WardMonster actor){
                tour=owner;monster=actor;nest=actor.nest;
                hero=tour.player;camera=hero.view;
                throat=new SpiderThroat(monster);
                reaction=new HororaTumble(hero);
                acid=new SpiderAcid(nest.transform);
                // Keep both closing leaves clear. Stage the same action from either entry.
                var p=hero.transform.position;
                p.x=Clamp(p.x,nest.Center.x-2.04f,nest.Center.x+2.38f);
                p.y=.022f;
                stand=p;
                var delta=Vector3.ProjectOnPlane(nest.Center-p,Vector3.up);
                axis=delta.sqrMagnitude<.25f?Vector3.right:delta.normalized;
                side=Vector3.Cross(Vector3.up,axis);
                facing=Quaternion.LookRotation(-axis);
                hero.Teleport(p);
                hero.transform.rotation=Quaternion.LookRotation(axis);
                hero.yaw=hero.transform.eulerAngles.y;
                hero.pitch=7;
                impact=P(0,0,.73f);
                retreat=P(0,0,3.02f);
                stain=P(.43f,-.01f,-.17f);
                first=stand.z>nest.Center.z?0:1;
                monster.transform.SetPositionAndRotation(nest.AboveHole,facing);
                monster.DenMotion("Idle");
                fill=new GameObject("Orthopedics reflected light").AddComponent<Light>();
                fill.transform.SetParent(nest.transform,false);
                fill.range=4.6f;
                fill.color=new Color(.73f,.85f,.89f);
                land=Resources.Load<AudioClip>("WardAudio/SpiderLand");
                hiss=Resources.Load<AudioClip>("WardAudio/SpiderAcid");
                roar=Resources.Load<AudioClip>("WardAudio/SpiderRoar");
                shove=Resources.Load<AudioClip>("WardAudio/SpiderImpact");
                tour.sujinYelp=Resources.Load<Texture2D>("HororaArarak");
            }
            Vector3 P(float x,float y,float z)=>stand+side*x+Vector3.up*y+axis*z;
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,time));
            internal void Tick(float dt){
                float previous=time;
                time+=dt;
                bool At(float t)=>previous<t&&time>=t;
                if(At(.31f))monster.DenMotion("Descend",1.04f);
                if(At(1.45f)){
                    tour.cues.PlayOneShot(land,.74f);
                    nest.Burst(impact,.85f);
                }
                if(At(1.78f))monster.DenMotion("Idle");
                if(At(2.98f))tour.cues.PlayOneShot(hiss,.79f);
                if(At(4.55f))tour.opening.Begin(hero,ArrivalDialogue.Scene.SpiderPush);
                if(At(5.81f)){
                    monster.DenMotion("HitHeavy");
                    tour.cues.PlayOneShot(shove,.68f);
                }
                if(At(6.52f)){
                    tour.opening.Next();
                    monster.DenMotion("Idle");
                    tour.cues.PlayOneShot(roar,.83f);
                }
                if(At(8.1f)){
                    monster.DenMotion("AttackWeb",1.25f);
                }
                if(At(9.54f))monster.DenMotion("AttackWeb",1.25f);
                if(At(10.96f)){
                    monster.DenMotion("Idle");
                    tour.opening.Begin(hero,ArrivalDialogue.Scene.SpiderChallenge);
                }
                if(At(12.85f))tour.opening.Next();
            }
            internal void Pose(){
                float fall=E(.34f,1.46f);
                var root=monster.transform;
                var pos=Vector3.Lerp(nest.AboveHole,impact,E(.91f,1.46f));
                pos.y=Lerp(nest.AboveHole.y,impact.y,fall);
                float push=E(5.78f,6.36f);
                pos=Vector3.Lerp(pos,retreat,push)+Vector3.up*(.88f*push*(1-push));
                Quaternion Aim(int index)=>Quaternion.LookRotation(Vector3.ProjectOnPlane(retreat-nest.Target(index),Vector3.up));
                var rotation=Quaternion.Slerp(facing,Aim(first),E(7.91f,8.48f));
                rotation=Quaternion.Slerp(rotation,Aim(1-first),E(9.39f,9.94f));
                root.SetPositionAndRotation(pos,Quaternion.Slerp(rotation,facing,E(10.77f,11.32f)));
                float hold=E(1.29f,1.91f)*(1-E(5.77f,6.11f));
                monster.DenPose(hold,E(6.47f,6.88f)*(1-E(7.49f,8.04f)),time);
                // Lift the head off the collar, then split the throat on the first vocal hit.
                float stretch=E(6.4f,6.76f)*(1-E(7.66f,8.06f));
                float open=E(6.52f,6.72f)*(1-E(7.56f,7.96f));
                open*=.95f+.035f*Sin(29*time)+.015f*Sin(47*time);
                throat.Pose(stretch,open);
                reaction.SpiderBrace(time);
                acid.Sample(monster.Mouth,stain,time-1.98f);
                tour.yelpScale=E(3.65f,3.74f)*(1+.13f*Sin(PI*E(3.65f,3.88f)))*(1-E(4.33f,4.48f));
                if(time<1.58f)nest.Tether(monster.SilkOrigin,1,1-E(1.05f,1.55f));
                else if(time<1.9f)nest.StopShots();
                if(time>=8.51f&&time<9.94f)nest.Cast(first,monster.SilkOrigin,time-8.51f);
                if(time>=9.94f&&time<11.39f)nest.Cast(1-first,monster.SilkOrigin,time-9.94f);
                CameraShot();
            }
            void Shot(Vector3 eye,Vector3 target,float lens,float roll=0,float power=2.5f){
                var line=eye-target;
                if(Physics.SphereCast(target,.105f,line.normalized,out var hit,line.magnitude,1,QueryTriggerInteraction.Ignore))
                    eye=target+line.normalized*Max(.16f,hit.distance-.05f);
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye)*Quaternion.Euler(0,0,roll));
                camera.fieldOfView=lens;
                fill.transform.position=Vector3.Lerp(eye,target,.3f)+Vector3.up*.4f;
                fill.intensity=power;
            }
            void CameraShot(){
                var face=monster.SpiderHead;
                if(time<1.06f){
                    Shot(P(.49f,1.22f,.18f),Vector3.Lerp(nest.Center+Vector3.up*3.85f,face,E(.41f,1.05f)),56-6*E(0,.58f),-4,5.6f);
                }else if(time<2.13f){
                    float kick=Sin(time*83)*E(1.41f,1.46f)*(1-E(1.46f,1.77f));
                    Shot(P(2.54f,1.04f,-.39f),P(0,1.47f-.77f*E(1.08f,1.69f)+.056f*kick,.45f),54,3*kick,4);
                }else if(time<2.83f){
                    Shot(P(.72f,.66f,-.47f),monster.Mouth-Vector3.up*(.084f+.15f*E(2.51f,2.83f)),39,-4,1.04f);
                }else if(time<3.57f){
                    Shot(stain+side*.54f+Vector3.up*.31f+axis*.18f,stain+Vector3.up*.073f,41,0,.52f);
                }else if(time<4.56f){
                    Shot(tour.head.position+side*.85f+axis*.22f+Vector3.up*.52f,tour.head.position+Vector3.up*.076f,42,3,1.34f);
                }else if(time<6.53f){
                    float wide=E(5.43f,6.41f);
                    Shot(P(1.96f+wide*1.47f,.67f+wide*.68f,-.22f),P(0,.59f+wide*.27f,.22f+wide*.96f),49+wide*7,-4+wide*7,3.7f+wide);
                }else if(time<8.1f){
                    float roar=E(6.52f,6.86f);
                    var throatCenter=face-Vector3.up*(.049f*roar);
                    Shot(throatCenter-axis*(1.29f-.46f*roar)+side*.11f+Vector3.up*.11f,throatCenter,44,roar*Sin(time*49)*.89f,1.27f);
                }else if(time<10.98f){
                    int i=time<9.54f?first:1-first;
                    float start=i==first?8.51f:9.94f;
                    var end=nest.Target(i);
                    var focus=Vector3.Lerp(monster.SilkOrigin,end,E(start-.17f,start+.4f));
                    var eye=Vector3.Lerp(retreat+Vector3.right*1.38f+Vector3.up*1.65f+Vector3.forward*(i==0?1:-1),
                        end+new Vector3(2.67f,.19f,i==0?1.03f:-1.03f),E(start-.2f,start+.61f));
                    Shot(eye,focus,61,0,4.1f);
                }else{
                    Shot(P(.72f,1.36f,1.18f),P(0,1.31f,0),42,0,1.63f);
                }
            }
            internal void Dispose(){
                if(tour.opening&&tour.opening.Active&&tour.opening.Current is ArrivalDialogue.Scene.SpiderPush or ArrivalDialogue.Scene.SpiderChallenge)
                    tour.opening.Next();
                tour.sujinYelp=null;
                tour.yelpScale=0;
                throat.Dispose();
                acid.Dispose();
                if(fill)Destroy(fill.gameObject);
            }
        }
    }
}
