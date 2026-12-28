using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Reuse the combat shader with a separate hand history for each of the two claws.
        internal sealed class Swipe {
            internal readonly Vector4[] path=new Vector4[40];
            internal int count;
            internal void Push(Vector3 tip,Vector3 span){
                if(count>0&&Time.time-path[0].w>.15f)count=0;
                if(count<2||path[0].w-path[2].w>=.009f){
                    count=Mathf.Min(count+1,20);
                    System.Array.Copy(path,0,path,2,(count-1)*2);
                }
                path[0]=new Vector4(tip.x,tip.y,tip.z,Time.time);
                path[1]=span;
            }
        }
        Swipe[] swipes;
        OxygenHose hose;
        CastRush rushDust;
        Material patientInk;
        PatientParticles[] strokes;
        MaterialPropertyBlock patientProps;
        float splatterAt=-10;
        Vector3 splatterPoint;
        void BeginPatientFX(){
            BindUpperBody();
            if(strike.clip=="AttackHammer"){
                rushDust??=new CastRush(transform);
                rushDust.Reset();
            }
            if(!patientInk){
                patientInk=new Material(Resources.Load<Shader>("HororaStrike"));
                patientProps=new MaterialPropertyBlock();
                strokes=new[]{new PatientParticles(transform,patientInk,120),new PatientParticles(transform,patientInk,120),
                    new PatientParticles(transform,patientInk,49)};
                swipes=new[]{new Swipe(),new Swipe()};
            }
            foreach(var track in swipes)track.count=0;
        }
        void ReleasePatientFX(){
            rushDust?.Release();
            rushDust=null;
            if(strokes!=null)foreach(var stroke in strokes)stroke.Release();
            strokes=null;
            if(patientInk)Destroy(patientInk);
            patientInk=null;
            splatterAt=-10;
        }
        void PatientImpactFX(Vector3 target){
            splatterAt=Time.time;
            splatterPoint=target+Vector3.up*(tour.player.Crouched?.72f:1.17f)-transform.forward*.2f;
            if(strike.clip=="AttackHose")splatterPoint.y=transform.position.y+1.06f;
        }
        void DrawPatientFX(){
            if(draining)PoseDrain();
            hose?.Pose(Motion,attacking?attackTime/clips[Motion].length:0,Time.deltaTime);
            if(draining)WrapDrainHose();
            if(!patientInk)return;
            rushDust?.Draw(wrists[1],attacking&&Motion=="AttackHammer"?attackTime:0,
                RushStart,RushEnd,CastCharging);
            foreach(var stroke in strokes)stroke.Hide();
            void Render(int index,int count,Vector3 center){
                patientProps.SetFloat("_Hostile",2);
                strokes[index].Draw(count,center,patientProps);
                patientProps.Clear();
            }
            void Trail(int index,Vector3 point,Vector3 span,bool active){
                var track=swipes[index];
                if(active&&Time.deltaTime>0)track.Push(point,span);
                if(track.count<2||Time.time-track.path[0].w>.15f)return;
                patientProps.SetVectorArray("_Path",track.path);
                patientProps.SetFloat("_Samples",track.count);
                patientProps.SetVector("_Stroke",new Vector4(Time.time,track.path[0].w+.02f,.58f,0));
                Render(index,track.count*6,point);
            }
            if(attacking&&Motion==strike.clip){
                float u=attackTime/clips[Motion].length;
                if(Motion=="AttackHose"){
                    Trail(0,hose.Tip,-transform.up*.135f,u>.30f&&u<.45f);
                }else{
                    for(int i=0;i<2;i++){
                        bool sweep=Motion switch {
                            "AttackLatch"=>u>.24f&&u<.44f,
                            "AttackTwin"=>i==0?u>.305f&&u<.49f:u>.49f&&u<.69f,
                            "AttackHammer"=>i==1&&attackTime>2.6f&&attackTime<2.94f,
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
            Render(2,49,splatterPoint);
        }
    }
}
