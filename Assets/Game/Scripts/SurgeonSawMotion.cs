using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Keep the foot targets from the sampled stride. Rotate the pelvis first,
        // then let the ribs, neck and unoccupied arms catch up at different rates.
        void PoseSurgeonWeight(){
            BindUpperBody();
            float t=attackTime;
            float hipTurn=0,twist=0,bank=0,depth=0,sink=0,lag=0,plant=0;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            int count=throwingBottle?volleySize:surgeonChain.Length;
            for(int i=0;i<count;i++){
                if(Hunting&&i>=3||surgeonChain==staggerCuts&&i>=2)break;
                float at=throwingBottle?FirstThrow+i*ThrowGap:CutAt(i);
                float wind=throwingBottle?FirstThrow:i==0?at:at-CutAt(i-1);
                if(t<at-wind||t>=at+.31f)continue;
                string move=throwingBottle?null:surgeonChain[i];
                bool strong=move is "AttackHeavySaw" or "AttackHeavyCross";
                float sign=throwingBottle||move=="AttackForceps"?-1:1;
                float load=Ease(at-wind,at-.105f);
                float spring=Ease(at-.165f,at+.012f);
                float drive=Ease(at-.10f,at+.042f);
                float catchUp=Ease(at-.045f,at+.105f);
                float relax=1-Ease(at+.07f,at+.31f);
                float force=(throwingBottle?1.16f:strong?1.02f:.86f)*relax;
                float lead=force*(load-1.85f*spring);
                hipTurn+=sign*lead*12;
                twist+=sign*force*(load-1.84f*drive)*10;
                bank+=sign*force*(load-2*drive)*5;
                lag+=sign*force*(load-1.82f*catchUp);
                depth+=force*(.097f*spring-.043f*load);
                sink+=force*(.048f*load+.036f*catchUp);
                plant+=sign*force*load;
            }
            if(sink<=0)return;
            var before=hip.position;
            var pose=hip.rotation;
            hip.localPosition+=new Vector3(hipTurn*.004f,-sink,depth);
            hip.localRotation*=Quaternion.Euler(0,hipTurn,bank*.35f);
            chestJoint.localRotation*=Quaternion.Euler(depth*115,twist-hipTurn*.52f,bank);
            patientHead.parent.localRotation*=Quaternion.Euler(-depth*48,-twist*.66f,-bank*.35f);
            patientHead.localRotation*=Quaternion.Euler(4*lag,-lag*6,lag*4);
            for(int i=0;i<2;i++){
                float side=i==0?1:-1;
                float free=Mathf.Clamp01(-side*plant);
                shoulders[i].localRotation*=Quaternion.Euler(13*lag*side,free*side*18,free*side*11);
                elbows[i].localRotation*=Quaternion.Euler(-12*free-7*lag*side,side*7*free,0);
                wrists[i].localRotation*=Quaternion.Euler(8*lag*side,0,7*lag);
                var leg=hip.Find(i==0?"LegR0":"LegL0");
                var knee=leg.GetChild(0);
                var ankle=knee.GetChild(0);
                var rotation=pose*Quaternion.Inverse(hip.rotation);
                var target=before+rotation*(ankle.position-hip.position);
                var foot=rotation*ankle.rotation;
                var pole=transform.InverseTransformDirection(knee.position-leg.position);
                new HororaTumble.Limb(leg,knee,ankle).Reach(transform,transform.InverseTransformPoint(target),
                    new Vector3(pole.x,0,Mathf.Max(.4f,pole.z)),1);
                ankle.rotation=foot;
            }
        }

        // The saw follows one continuous arc across both clips. Use the combat
        // clock for the loaded poses as well as the two contact planes.
        bool ChoreographedSaw=>attacking&&(Hunting||surgeonChain==staggerCuts)&&
            attackTime>=CutAt(Hunting?2:1)+.073f;

        void PoseSawChain(){
            BindUpperBody();
            bool doubleCut=Hunting;
            float start=CutAt(doubleCut?2:1)+.073f;
            float finish=CutAt(doubleCut?4:3);
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float weight=Ease(start,start+.18f)*(1-Ease(finish+.13f,finish+.32f));
            if(weight<=0)return;
            float load=Ease(start,finish-.15f);
            float feint=0,punch=0,angle,pitch,lean,twist,bank,drop,step;
            float recoil=Ease(finish+.02f,finish+.145f);
            float hit=Ease(finish-.15f,finish+.15f);
            if(doubleCut){
                float first=CutAt(3);
                float draw=Ease(start,first-.11f);
                float outCut=Ease(first-.165f,first+.165f);
                float back=Ease(first+.03f,finish-.075f);
                float turn=Ease(first-.23f,first+.15f)-Ease(finish-.22f,finish+.14f);
                // The return climbs from the opposite hip instead of lifting the saw twice.
                angle=32+43*draw-134*outCut-20*back+150*hit-20*recoil;
                pitch=-63-61*draw+53*outCut+25*back-85*hit+32*recoil;
                twist=39*draw-77*turn-15*back+13*hit;
                lean=-13*draw+44*outCut-22*back+19*hit;
                bank=13*draw-26*turn;
                drop=.064f*draw+.11f*outCut-.064f*back+.06f*hit;
                step=.17f*outCut-.09f*back+.11f*hit;
            }else{
                // Break the first lift with a short false chop. The free arm
                // jabs while the blade is pulled up past the opposite shoulder.
                float raise=Ease(start,1.015f);
                feint=Ease(.966f,1.12f)*(1-Ease(1.12f,1.54f));
                punch=Ease(1.13f,1.35f)*(1-Ease(1.37f,1.73f));
                float rear=Ease(1.45f,2.01f);
                float slam=Ease(finish-.21f,finish+.09f);
                angle=44-19*raise+15*punch-19*rear-29*hit;
                pitch=-57-64*raise+39*feint-42*rear+125*hit+13*recoil;
                twist=28*raise-21*feint+14*punch-23*rear-24*slam;
                lean=-15*raise+27*feint+24*punch-9*rear+62*slam-10*recoil;
                bank=11*raise-17*punch-5*rear-18*slam;
                drop=.05f*raise+.064f*feint+.08f*punch+.034f*rear+.11f*slam-.04f*recoil;
                step=.09f*feint+.14f*punch-.08f*rear+.26f*slam;
            }
            var facing=transform.rotation;
            hip.localPosition=Vector3.Lerp(hip.localPosition,hipRest+new Vector3(.002f*twist,-drop,step),weight);
            hip.localRotation=Quaternion.Slerp(hip.localRotation,Quaternion.Euler(0,.26f*twist,0),weight);
            chestJoint.rotation=Quaternion.Slerp(chestJoint.rotation,facing*Quaternion.Euler(lean,twist,bank),weight);
            patientHead.rotation=Quaternion.Slerp(patientHead.rotation,facing*Quaternion.Euler(lean*.42f+6,twist*.21f,bank*.4f),weight);

            float turnTime=doubleCut?CutAt(3):1.35f;
            float lead=Ease(turnTime-.36f,turnTime-.04f);
            float follow=Ease(finish-.42f,finish-.10f);
            float drive=Ease(finish-.24f,finish+.045f);
            patientHead.parent.localRotation*=Quaternion.Euler(weight*(5*lead-9*follow+7*drive),weight*(-7*lead+9*drive),weight*6*(follow-drive));

            // Brace the two feet under the shifting pelvis. Bend at the knees,
            // keeping both soles aligned to the floor through the follow-through.
            void Brace(string leg,float side){
                var top=hip.Find(leg);
                var knee=top.Find(leg+"Mid");
                var foot=knee.Find(leg+"Tip");
                var goal=hipRest+top.localPosition+knee.localPosition+foot.localPosition;
                float phase=side<0?lead:follow;
                goal.z+=.22f*phase-.095f;
                goal.x+=side*.075f*phase;
                goal.y+=.125f*Mathf.Sin(phase*Mathf.PI);
                new HororaTumble.Limb(top,knee,foot).Reach(transform,goal,new Vector3(.36f*side,0,1),weight,true);
            }
            Brace("LegR0",1);
            Brace("LegL0",-1);
            var shoulder=chestJoint.Find("AuxR");
            var elbow=shoulder.Find("AuxRMid");
            var grip=elbow.Find("AuxRTip");
            var hand=Quaternion.Euler(pitch,angle,0);
            var wrist=transform.InverseTransformPoint(shoulder.position)
                +Quaternion.Euler(pitch*.76f-21,angle-12,0)*Vector3.down*.82f;
            new HororaTumble.Limb(shoulder,elbow,grip).Reach(transform,wrist,new Vector3(1,-.55f,-.34f),weight);
            grip.rotation=Quaternion.Slerp(grip.rotation,facing*hand*Quaternion.Euler(0,0,-13),weight);
            var free=chestJoint.Find("AuxL");
            var mid=free.Find("AuxLMid");
            var fist=mid.Find("AuxLTip");
            var guard=new Vector3(-.81f,1.13f+.41f*load,.34f-.24f*hit);
            new HororaTumble.Limb(free,mid,fist).Reach(transform,
                Vector3.Lerp(guard,new Vector3(-.04f,1.18f,1.39f),punch),new Vector3(-1,-.4f,-.18f),weight);
            fist.rotation=Quaternion.Slerp(fist.rotation,facing*Quaternion.Euler(-75,12,0),weight*punch);
            // Let the upper arms counterbalance the working pair.
            for(int i=0;i<2;i++){
                float side=i==0?1:-1;
                shoulders[i].localRotation=Quaternion.Slerp(shoulders[i].localRotation,
                    Quaternion.Euler(18*side*hit-12*feint,side*15-twist*.54f,side*(12+18*load-28*hit)),weight);
                wrists[i].localRotation*=Quaternion.Euler(weight*(13*lead-22*drive),side*weight*17*recoil,side*weight*bank);
                elbows[i].localRotation=Quaternion.Slerp(elbows[i].localRotation,
                    Quaternion.Euler(23*load-39*hit,side*12,side*(18*punch-14*hit)),weight);
            }
        }
    }
}
