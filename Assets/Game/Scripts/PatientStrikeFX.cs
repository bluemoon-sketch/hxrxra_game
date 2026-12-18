using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Reuse the combat shader with a separate hand history for each of the two claws.
        sealed class Swipe {
            internal readonly Vector4[] path=new Vector4[40];
            internal int count;
            internal void Push(Vector3 tip,Vector3 span){
                if(count<2||path[0].w-path[2].w>=.009f){
                    count=Mathf.Min(count+1,20);
                    System.Array.Copy(path,0,path,2,(count-1)*2);
                }
                path[0]=new Vector4(tip.x,tip.y,tip.z,Time.time);
                path[1]=span;
            }
        }
        Swipe[] swipes;
        Transform nozzle;
        Material patientInk;
        MaterialPropertyBlock patientProps;
        float splatterAt=-10;
        Vector3 splatterPoint;
        void BeginPatientFX(){
            BindUpperBody();
            if(!patientInk){
                patientInk=new Material(Resources.Load<Shader>("HororaStrike"));
                patientProps=new MaterialPropertyBlock();
                swipes=new[]{new Swipe(),new Swipe()};
                if(upperKind==UpperKind.Oxygen)nozzle=patientHead.Find("Hose/HoseEnd");
            }
            foreach(var track in swipes)track.count=0;
        }
        void ReleasePatientFX(){
            if(patientInk)Destroy(patientInk);
            patientInk=null;
            splatterAt=-10;
        }
        void PatientImpactFX(Vector3 target){
            splatterAt=Time.time;
            splatterPoint=target+Vector3.up*(tour.player.Crouched?.72f:1.17f)-transform.forward*.2f;
        }
        void DrawPatientFX(){
            if(!patientInk)return;
            void Render(int count,Vector3 center){
                var draw=new RenderParams(patientInk){
                    camera=tour.player.view,worldBounds=new Bounds(center,Vector3.one*5),
                    matProps=patientProps,receiveShadows=false
                };
                patientProps.SetFloat("_Hostile",1);
                Graphics.RenderPrimitives(draw,MeshTopology.Triangles,count*6);
                patientProps.Clear();
            }
            void Trail(int index,Vector3 point,Vector3 span,bool active){
                var track=swipes[index];
                if(active&&Time.deltaTime>0)track.Push(point,span);
                if(track.count<2||Time.time-track.path[0].w>.15f)return;
                patientProps.SetVectorArray("_Path",track.path);
                patientProps.SetFloat("_Samples",track.count);
                patientProps.SetVector("_Stroke",new Vector4(Time.time,track.path[0].w+.02f,.58f,0));
                Render(track.count*6,point);
            }
            if(attacking&&Motion==strike.clip){
                float u=attackTime/clips[Motion].length;
                if(Motion=="AttackHose"){
                    var tip=nozzle.TransformPoint(-.045f,-.592f,.16f);
                    Trail(0,tip,-transform.up*.125f,u>.31f&&u<.54f);
                }else{
                    bool latch=Motion=="AttackLatch";
                    float grip=latch&&tour.player.HeldBy(this)?Mathf.SmoothStep(0,1,(u-.39f)/.07f)*
                        (1-Mathf.SmoothStep(0,1,(u-.71f)/.09f)):0;
                    for(int i=0;i<2;i++){
                        if(grip>0){
                            var shoulder=tour.player.transform.position+Vector3.up*(tour.player.Crouched?.88f:1.34f)
                                +transform.right*(i==0?.19f:-.19f);
                            Grip(i,shoulder+transform.forward*.13f,grip);
                        }
                        bool sweep=Motion switch {
                            "AttackLatch"=>u>.24f&&u<.44f,
                            "AttackTwin"=>u>.295f+i*.085f&&u<.55f+i*.085f,
                            "AttackHammer"=>i==1&&u>.762f&&u<.85f,
                            "AttackSweep"=>i==1&&u>.32f&&u<.53f,
                            _=>false
                        };
                        var direction=(wrists[i].position-elbows[i].position).normalized;
                        Trail(i,wrists[i].position+direction*.16f,-direction*.34f,sweep);
                    }
                }
            }
            float age=Time.time-splatterAt;
            if(age>=.43f)return;
            patientProps.SetVector("_Stroke",new Vector4(age,-1,.84f,0));
            patientProps.SetVector("_Hit",new Vector4(splatterPoint.x,splatterPoint.y,splatterPoint.z,splatterAt));
            patientProps.SetVector("_Normal",-transform.forward);
            Render(49,splatterPoint);
        }
    }
}
