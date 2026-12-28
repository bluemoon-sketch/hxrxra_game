using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        internal bool SettledSpider=>collapse>=.95f;
        internal float serumPain;

        void FoldSpider(){
            float down=SmoothStep(0,1,collapse/.89f);
            float breath=tour.fallenSuhyeon==this?.014f*Sin(Time.time*3.6f):0;
            float spasm=serumPain*Sin(Time.time*39);
            hip.localPosition=hipRest+Vector3.up*(breath+spasm*.047f-Min(.55f,hipRest.y*.71f)*down);
            hip.localRotation=Quaternion.Euler(16*down,spasm*9,6*down+spasm*5);
            var trunk=patientHead.parent.parent;
            trunk.localRotation=Quaternion.Slerp(trunk.localRotation,Quaternion.Euler(38-32*serumPain,0,-9+12*spasm),down);
            patientHead.localRotation=Quaternion.Slerp(patientHead.localRotation,Quaternion.Euler(21,14,18+8*spasm),down);
            if(tour.fallenSuhyeon!=this)BurnAfterFall(.91f);
        }

        internal void FinishSpider(){
            partitions.FlashAt(Mouth,true);
            collapse=.91f;
        }
    }

    public sealed partial class HospitalTour {
        internal WardMonster fallenSuhyeon;
        Material syringeMaterial,faceMaterial,shirtMaterial,jeansMaterial;

        static Material SuhyeonMaterial(string print,bool ink=false){
            var mat=new Material(Resources.Load<Shader>("Suhyeon/Recovery"));
            mat.mainTexture=Resources.Load<Texture2D>("Suhyeon/"+print);
            if(ink){
                mat.SetFloat("_Face",1);
                mat.SetTexture("_Ink",Resources.Load<Texture2D>("Suhyeon/Face"));
            }
            return mat;
        }
        void ReleaseSuhyeonMaterials(){
            Destroy(syringeMaterial);Destroy(faceMaterial);Destroy(shirtMaterial);Destroy(jeansMaterial);
        }
        Transform EmptySyringe(Transform parent){
            var model=Instantiate(Resources.Load<GameObject>("Suhyeon/Ampoule"),parent,false);
            model.name="Empty syringe";
            if(!syringeMaterial)syringeMaterial=SuhyeonMaterial("KimSyringe");
            foreach(var r in model.GetComponentsInChildren<Renderer>())r.sharedMaterial=syringeMaterial;
            model.transform.localScale=Vector3.one*.089f;
            return model.transform;
        }

        Transform RestoreSuhyeon(Vector3 point,Quaternion turn){
            var human=Instantiate(Resources.Load<GameObject>("Suhyeon/SuhyeonRest"),floors[1].transform,false);
            // The imported figure lies along local -Z, head towards the rescuer.
            human.transform.SetPositionAndRotation(new Vector3(point.x,.016f,point.z),turn*Quaternion.Euler(0,180,0));
            faceMaterial=SuhyeonMaterial("KimHead",true);
            shirtMaterial=SuhyeonMaterial("KimHoodie");
            jeansMaterial=SuhyeonMaterial("KimSuhyeon");
            foreach(var r in human.GetComponentsInChildren<Renderer>()){
                r.sharedMaterial=r.name switch{
                    "Jeans" or "HandL" or "HandR"=>jeansMaterial,
                    "Hoodie"=>shirtMaterial,
                    _=>faceMaterial
                };
            }
            return human.transform;
        }

        void FindSuhyeon(){
            var actor=fallenSuhyeon;
            if(level!=1||!actor||!actor.SettledSpider||!actor.isActiveAndEnabled)return;
            var p=player.transform.position;
            var point=Vector3.Lerp(actor.transform.position,actor.Mouth,.52f);
            if((point-p).sqrMagnitude>2.35f*2.35f||Vector3.Dot(FlatDirection(point-p),player.view.transform.forward)<.22f||
               Physics.Linecast(p+Vector3.up*1.3f,point,1,QueryTriggerInteraction.Ignore))return;
            focus=new Focus{kind=FocusKind.Suhyeon,root=actor.transform,mesh=actor.GetComponent<SkinnedMeshRenderer>()};
            showAim=true;
            canOpen=canClose=false;
        }

        IEnumerator DecideSuhyeon(){
            InSequence=true;
            var actor=fallenSuhyeon;
            var hero=player.transform;
            var beam=player.flashlight;
            float power=beam.intensity,lens=player.view.fieldOfView;
            var sample=progress.ponyeoBloodSample;
            try{
                player.StopLocomotion();
                yield return sample?SilkChoice("포녀의 혈청을 주입한다","깨살"):SilkChoice("깨살","그만둔다");
                if(!sample&&silkIndex==1)yield break;
                bool restore=sample&&silkIndex==0;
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
                        silkScene=()=>{
                            pose.GrabFloorKey(point-dir*.075f,reach);
                            var axis=(point-hand.position).normalized;
                            syringe.SetPositionAndRotation(hand.position+axis*.04f,Quaternion.LookRotation(axis,side));
                            FilmShot(eye,focusPoint,48-7*reach);
                        };
                        yield return Shot(1.36f,u=>reach=Soft(u/.43f)*(1-Soft((u-.7f)/.3f)));
                    }finally{
                        silkScene=null;
                        if(syringe)Destroy(syringe.gameObject);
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
                        PoseRightArm(Vector3.Lerp(hand.position,wrist,raise*relax),hand.rotation,side-dir*.35f);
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
            var facing=Quaternion.LookRotation(FlatDirection(player.transform.position-center));
            var fx=new GameObject("Serum recovery");
            var pulse=new GameObject("Serum glow").AddComponent<Light>();
            pulse.transform.SetParent(fx.transform,false);
            pulse.transform.position=center+Vector3.up*.92f;
            pulse.range=3.25f;
            pulse.color=new Color(.49f,1,.94f);
            var material=new Material(Resources.Load<Shader>("SpiderSilk"));
            // SilkLayer submits world-space vertices and needs an identity parent for culling.
            var rays=new SilkLayer(fx.transform,material,"Unravelling");
            var partition=actor.GetComponent<WardPartitions>();
            Transform human=null;
            try{
                FilmSound("WardAudio/SpiderRoar",.6f);
                yield return Shot(4.3f,u=>{
                    float charge=Soft(u/.47f),burst=Exp(-Abs(u-.53f)*19);
                    float release=Soft((u-.53f)/.31f);
                    actor.serumPain=Sin(PI*charge);
                    if(!human){
                        partition.SetFade(Soft((u-.4f)/.13f));
                        if(u>=.53f){
                            actor.gameObject.SetActive(false);
                            human=RestoreSuhyeon(center,facing);
                        }
                    }
                    pulse.intensity=3.5f*charge*(1-release)+burst*22;
                    rays.Begin();
                    for(int i=0;i<54;i++){
                        float seed=i*2.39996f,start=seed+u*17;
                        Vector3 Ring(float t){
                            float height=Repeat(i*.271f+u*1.41f+t*.19f,1);
                            float a=start+t*2.1f;
                            float r=(1.46f-.74f*charge+.13f*Sin(seed*12))*(1+.76f*release);
                            return center+new Vector3(r*Cos(a),.04f+height*(1.94f-charge*.83f),r*Sin(a));
                        }
                        var last=Ring(0);
                        for(int j=1;j<=13;j++){
                            float f=j/13f;
                            var next=Ring(f);
                            if(Abs(next.y-last.y)<.13f)
                                rays.Line(last,next,(.009f+.018f*burst)*Sin(PI*f),new Color(.63f+burst,1,.91f,charge*(1-release)));
                            last=next;
                        }
                    }
                    rays.Submit();
                    var eye=center+facing*Vector3.Lerp(new Vector3(1.76f,1.82f,-1.4f),new Vector3(.32f,1.26f,-.31f),release);
                    var aim=center+Vector3.up*Lerp(.77f,.16f,release)+facing*Vector3.forward*.4f*release;
                    FilmShot(eye,aim,Lerp(59,39,release),.56f*actor.serumPain);
                });
            }finally{
                rays.Dispose();
                Destroy(material);
                Destroy(fx);
            }
        }
    }
}
