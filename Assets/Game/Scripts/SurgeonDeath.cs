using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class WardMonster {
        SurgeonFall surgeonFall;
        void BeginSurgeonDeath(){
            RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            surgeonChain=null;
            throat.Stop();
            footfalls.Stop();
            surgeonFall=new SurgeonFall(hip);
            clips.Stop();
            SurgeonBurst(hip.TransformPoint(0,.58f,.31f),.73f);
            SurgeonCue("HeavyCross");
        }

        void CollapseSurgeon(){
            const float impact=1.67f,settled=2.68f;
            float t=collapse;
            bool Crossed(float beat)=>t>=beat&&t-Time.deltaTime<beat;
            if(surgeonFall!=null){
                surgeonFall.Pose(t);
                if(partitions){
                    float flicker=.45f+.55f*Mathf.Cos(t*39);
                    float light=Mathf.Lerp(1.5f,flicker,Mathf.SmoothStep(0,1,(t-.48f)/.45f));
                    partitions.SurgeonEyeGain(light*(1-Mathf.SmoothStep(0,1,(t-1.25f)/.4f))-1);
                }
                if(t>=settled)surgeonFall=null;
            }
            if(Crossed(1.13f))tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.5f);
            if(Crossed(impact)){
                SurgeonSlamFX(transform.TransformPoint(0,0,-1.29f));
                tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/SurgeonBodyFall"),.82f);
            }
            if(Crossed(1.83f))tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/ClangA"),.21f);
            if(Crossed(2.12f))tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/ClangB"),.14f);
            DrawSurgeonFX();
            BurnAfterFall(settled);
        }

        // Solve in the upright actor frame. The initial pose may be anywhere in a swing.
        sealed class SurgeonFall {
            readonly Transform root,hips,chest,neck,head;
            readonly Transform[] bones;
            readonly Quaternion[] initial;
            readonly Vector3 start;
            readonly Chain left,right,scalpel,scissors,saw,hand;
            readonly struct Chain {
                readonly HororaTumble.Limb ik;
                readonly Transform tip;
                public Chain(Transform parent,string name){
                    var top=parent.Find(name);
                    var mid=top.Find(name+"Mid");
                    tip=mid.Find(name+"Tip");
                    ik=new HororaTumble.Limb(top,mid,tip);
                }
                public void Place(Transform root,Vector3 goal,Vector3 pole,Quaternion rotation){
                    ik.Reach(root,goal,pole,1);
                    tip.rotation=root.rotation*rotation;
                }
            }
            public SurgeonFall(Transform hip){
                hips=hip;root=hip.parent;
                chest=hip.Find("Chest");neck=chest.Find("Neck");head=neck.Find("Head");
                left=new Chain(hip,"LegL0");right=new Chain(hip,"LegR0");
                scalpel=new Chain(chest,"ArmR");scissors=new Chain(chest,"ArmL");
                saw=new Chain(chest,"AuxR");hand=new Chain(chest,"AuxL");
                start=hip.localPosition;
                bones=hip.GetComponentsInChildren<Transform>();
                initial=new Quaternion[bones.Length];
                for(int i=0;i<bones.Length;i++)initial[i]=bones[i].localRotation;
            }
            public void Pose(float t){
                float Ease(float a,float b)=>Mathf.SmoothStep(0,1,(t-a)/(b-a));
                float arc=Ease(0,.36f),sink=Ease(.48f,1.14f);
                float roll=Mathf.Clamp01((t-1.16f)/.51f);
                roll*=roll;
                float bounce=Ease(1.67f,1.77f)-Ease(1.77f,1.99f);
                float spasm=Ease(2.1f,2.19f)-Ease(2.19f,2.54f);
                float join=Ease(0,.32f);
                // Reset the bind axes for each solve so the previous frame never adds twist.
                foreach(var bone in bones)bone.localRotation=Quaternion.identity;
                hips.localPosition=Vector3.Lerp(start,new Vector3(-.09f*sink,1.26f-.94f*sink+.033f*bounce,
                    -.12f*arc-.59f*sink-.07f*roll),join);
                // Swing the long apron clear of the knees before the pelvis reaches the floor.
                float tuck=88*Ease(.44f,1.1f);
                hips.localRotation=Quaternion.Euler(-7*arc-tuck+roll,0,0);
                chest.localRotation=Quaternion.Euler(-13*arc+34*sink+tuck-114*roll+8*bounce,
                    -14*arc+28*sink-19*roll,9*arc-24*sink+12*roll);
                neck.localRotation=Quaternion.Euler(-22*arc+48*sink-26*roll+7*bounce,14*arc-38*sink,0);
                head.localRotation=Quaternion.Euler(-10*arc+17*sink-12*roll,8*arc-20*roll,-12*arc+22*sink-6*spasm);

                float kick=Ease(1.09f,1.86f);
                left.Place(root,new(-.32f-.23f*kick,.14f+.03f*kick,.23f*kick),new(-.65f,1,1-sink),Quaternion.Euler(-65*kick,-32*kick,0));
                right.Place(root,new(.41f+.22f*sink,.14f+.024f*kick,.05f+.07f*sink),new(.9f,1,1-sink),Quaternion.Euler(-36*kick,45*kick,0));

                // The free hand braces first. The instruments whip past it and strike in sequence.
                void Arm(Chain arm,Vector3 high,Vector3 low,Vector3 rest,Vector3 pole,Vector3 tool,Vector3 flat,float land){
                    float drop=Ease(land-.53f,land);
                    float tap=Ease(land,land+.07f)-Ease(land+.07f,land+.22f);
                    var goal=Vector3.Lerp(Vector3.Lerp(high,low,sink),rest,drop)+Vector3.up*(.07f*tap);
                    var angle=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(tool,flat),Ease(.52f,land));
                    arm.Place(root,goal,pole,angle);
                }
                Arm(hand,new(-1.04f,1.76f,.19f),new(-.71f,.21f,-.73f),new(-1.08f,.105f,-.81f),
                    new(-1,.65f,-.35f),new(.03f,-.22f,.03f),new(-1,0,.3f),1.67f);
                Arm(saw,new(1.12f,1.58f,.38f),new(1.08f,.72f,-.11f),new(1.11f,.11f,-.79f),
                    new(1,.51f,-.33f),new(.16f,-.68f,.08f),new(.43f,0,1),1.83f);
                Arm(scissors,new(-1.01f,2.4f,-.2f),new(-.96f,1.15f,.1f),new(-1.14f,.12f,-1.89f),
                    new(-1,.56f,.24f),new(.02f,.59f,.11f),new(-1,0,-.47f),1.95f);
                Arm(scalpel,new(.96f,2.66f,-.18f),new(.55f,1.51f,.38f),new(.94f,.12f+.115f*spasm,-2.12f),
                    new(1,.58f,.42f),new(-.31f,.25f,.07f),new(-.28f,0,-1),2.12f);
                if(join<1)for(int i=0;i<bones.Length;i++)
                    bones[i].localRotation=Quaternion.Slerp(initial[i],bones[i].localRotation,join);
            }
        }
    }
}
