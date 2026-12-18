using UnityEngine;

namespace Ponyeo {
    // The same centreline drives the skin importer, clip previews and live secondary motion.
    public sealed class OxygenHose {
        public const float Reach=3f;
        public const int Count=12;
        static readonly Vector3[] rest={
            new(.10302f,1.21f,.64186f), new(.093f,1.12f,.658f), new(.053f,1f,.67f),
            new(.035f,.88f,.664f), new(.054f,.76f,.636f), new(.09f,.64f,.603f),
            new(.099f,.52f,.584f), new(.078f,.4f,.579f), new(.064f,.28f,.57f),
            new(.039f,.17f,.598f), new(.019f,.122f,.668f), new(.013f,.098f,.785f)
        };
        public static Vector3 Bind(int i)=>rest[i];
        public static string Name(int i)=>i==0?"Hose":i==Count-1?"HoseEnd":"Hose"+i;

        readonly Transform actor;
        readonly Transform[] links=new Transform[Count];
        readonly Vector3[] coil=new Vector3[Count];
        readonly Vector3[] point=new Vector3[Count],previous=new Vector3[Count],guide=new Vector3[Count];
        readonly float[] lengths=new float[Count];
        bool primed;
        float tension;
        public Vector3 Tip=>links[Count-1].position;
        public Vector3 Wrap(Vector3 body,float side,float amount,float time){
            var right=actor.right*side;
            var forward=actor.forward;
            coil[0]=links[0].position;
            for(int i=1;i<Count;i++){
                float u=(i-1f)/(Count-2);
                float angle=Mathf.Lerp(.52f,7.27f,u);
                float radius=i==Count-1?.123f:.232f+.009f*Mathf.Sin(8*time+5*u);
                var target=body+Vector3.up*(1.16f-.158f*u)+
                    (right*Mathf.Sin(angle)-forward*Mathf.Cos(angle))*radius;
                if(i==1)target=Vector3.Lerp(coil[0],target,.63f)-forward*.105f;
                coil[i]=Vector3.Lerp(links[i].position,target,amount);
            }
            for(int i=0;i<Count-1;i++){
                var axis=actor.rotation*(rest[i+1]-rest[i]);
                var rot=Quaternion.FromToRotation(axis,coil[i+1]-coil[i])*actor.rotation;
                links[i].SetPositionAndRotation(coil[i],rot);
            }
            links[Count-1].SetPositionAndRotation(coil[Count-1],links[Count-2].rotation);
            float flow=(1-Mathf.Repeat((time-.43f)/.78f,1))*(Count-1);
            int k=Mathf.Min(Count-2,Mathf.FloorToInt(flow));
            return Vector3.Lerp(coil[k],coil[k+1],flow-k);
        }
        public OxygenHose(Transform actor,Transform start){
            this.actor=actor;
            links[0]=start;
            for(int i=1;i<Count;i++){
                links[i]=links[i-1].Find(Name(i));
                lengths[i]=(rest[i]-rest[i-1]).magnitude;
            }
        }
        // Verlet integration with the mask pinned. Carry part of the motion so a sprint
        // cannot pull the hose through the patient's knees. Constrain the ferrule to the floor.
        void Simulate(float dt){
            var root=guide[0];
            if(!primed||(root-point[0]).sqrMagnitude>1){
                for(int i=0;i<Count;i++)point[i]=previous[i]=guide[i];
                primed=true;
            }
            if(dt<=0)return;
            dt=Mathf.Min(dt,.08f);
            int steps=Mathf.CeilToInt(dt*100);
            float h=dt/steps,drag=Mathf.Exp(-4*h);
            var move=(root-point[0])/steps;
            float floor=actor.position.y+.045f;
            for(int step=0;step<steps;step++){
                point[0]+=move;
                for(int i=1;i<Count;i++){
                    var p=point[i];
                    var velocity=(p-previous[i])*drag;
                    var force=Physics.gravity+(guide[i]-p)*27;
                    previous[i]=p+move*.48f;
                    point[i]=previous[i]+velocity+force*(h*h);
                }
                for(int pass=0;pass<6;pass++){
                    for(int i=1;i<Count;i++){
                        var link=point[i]-point[i-1];
                        var correction=link-link.normalized*lengths[i];
                        if(i>1)point[i-1]+=correction*.5f;
                        point[i]-=correction*(i==1?1:.5f);
                        point[i].y=Mathf.Max(point[i].y,floor);
                        float depth=Vector3.Dot(point[i]-actor.position,actor.forward);
                        if(depth<.41f)point[i]+=actor.forward*(.41f-depth);
                    }
                }
            }
        }

        // A preview uses the neutral drape. In play it follows the animated mask with inertia.
        public void Pose(string motion,float u,float dt,bool preview=false){
            var start=links[0].position;
            var facing=actor.rotation;
            bool stab=motion=="AttackHose";
            float draw=stab?Mathf.SmoothStep(0,1,(u-.09f)/.21f)*(1-Mathf.SmoothStep(0,1,(u-.3f)/.14f)):0;
            float curl=motion=="AttackLatch"?Mathf.SmoothStep(0,1,(u-.12f)/.2f)*(1-Mathf.SmoothStep(0,1,(u-.72f)/.26f)):0;
            float bend=Mathf.Clamp01((1.24f+actor.position.y-start.y)*2.25f);
            guide[0]=start;
            for(int i=1;i<Count;i++){
                float f=i/(Count-1f);
                var curve=Quaternion.Euler(-6-49*bend*f-46*draw*f,0,(draw*31+curl*58)*f);
                guide[i]=guide[i-1]+facing*(curve*(rest[i]-rest[i-1]));
            }
            if(!preview)Simulate(dt);
            float thrust=stab?Mathf.SmoothStep(0,1,(u-.3f)/.135f)*(1-Mathf.SmoothStep(0,1,(u-.57f)/.25f)):0;
            tension=preview||stab?thrust:Mathf.MoveTowards(tension,0,dt*5);
            var target=actor.position+actor.forward*Reach+Vector3.up*1.06f;
            if(!preview&&tension>0&&Physics.Linecast(start,target,out var wall,1,QueryTriggerInteraction.Ignore))
                target=wall.point+wall.normal*.045f;
            var axis=target-start;
            // Leave the metal end fitting rigid. Only the corrugated section extends.
            float rubber=0;
            for(int i=1;i<Count-1;i++)rubber+=lengths[i];
            float stretch=Mathf.Max(1,(axis.magnitude-lengths[Count-1])/rubber);
            var anchor=start;
            for(int i=1;i<Count;i++){
                var bind=rest[i]-rest[i-1];
                var dir=guide[i]-guide[i-1];
                if(!preview)dir=Vector3.Slerp(dir,(point[i]-point[i-1]).normalized*lengths[i],.83f);
                dir=Vector3.Slerp(dir.normalized,axis.normalized,tension);
                float length=lengths[i]*(i==Count-1?1:Mathf.Lerp(1,stretch,tension*tension));
                // Unroll over the floor across several links, not just the last joint.
                float clearance=anchor.y-actor.position.y-.045f;
                float minY=-clearance/length;
                if(dir.y<0&&clearance<.23f)
                    minY=Mathf.Max(minY,dir.y*Mathf.SmoothStep(0,1,clearance/.23f));
                if(dir.y<minY){
                    var horizontal=Vector3.ProjectOnPlane(dir,Vector3.up);
                    if(horizontal.sqrMagnitude<.0001f)horizontal=actor.forward;
                    minY=Mathf.Clamp(minY,-1,1);
                    dir=horizontal.normalized*Mathf.Sqrt(1-minY*minY)+Vector3.up*minY;
                }
                var rotation=Quaternion.FromToRotation(facing*bind,dir)*facing;
                links[i-1].SetPositionAndRotation(anchor,rotation);
                anchor+=dir*length;
            }
            links[Count-1].SetPositionAndRotation(anchor,links[Count-2].rotation);
        }
    }
}
