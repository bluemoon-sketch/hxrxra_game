using UnityEngine;

namespace Ponyeo {
    // Run after the pharmacy door pose and the thoracic fight have posed the head.
    [DefaultExecutionOrder(150)]
    sealed class CrawlerSaliva : MonoBehaviour {
        static readonly int Starts=Shader.PropertyToID("_StartRadius");
        static readonly int Ends=Shader.PropertyToID("_EndRadius");
        const int Segments=7,Capacity=16;
        readonly Vector4[] starts=new Vector4[Capacity],ends=new Vector4[Capacity];
        struct Drop {
            public Vector3 p,velocity;
            public float age,wet;
            public bool active;
        }
        readonly Drop[] drops=new Drop[Capacity-Segments];
        int cursor,count;
        Transform head;
        Material ink;
        MaterialPropertyBlock props;
        PatientParticles particles;
        Vector3 lastLip,lag;
        float age,interval;
        void OnEnable(){
            head=transform.Find("Hip/Chest/Head");
            ink=new Material(Resources.Load<Shader>("CrawlerSaliva"));
            props=new MaterialPropertyBlock();
            particles=new PatientParticles(transform,ink,Capacity);
            age=0;interval=.43f;lag=Vector3.zero;
            lastLip=Lip;
        }
        // A few mm inside the wet corner of the lower lip.
        Vector3 Lip=>head.TransformPoint(-.021f,-.329f,.239f);
        void OnDisable(){
            particles?.Release();
            particles=null;
            if(ink)Destroy(ink);
            System.Array.Clear(drops,0,drops.Length);
        }
        void Piece(Vector3 a,float ra,Vector3 b,float rb){
            starts[count]=new Vector4(a.x,a.y,a.z,ra);
            ends[count++]=new Vector4(b.x,b.y,b.z,rb);
        }
        void LateUpdate(){
            float dt=Time.deltaTime;
            if(dt<=0)return;
            var lip=Lip;
            var velocity=Vector3.ClampMagnitude((lip-lastLip)/dt,3);
            lastLip=lip;
            lag=Vector3.Lerp(lag,-Vector3.ProjectOnPlane(velocity,Vector3.up)*.041f,1-Mathf.Exp(-13*dt));
            age+=dt;
            float phase=Mathf.Min(1,age/interval);
            float length=.008f+.16f*phase*phase;
            var tip=lip-Vector3.up*length+lag*phase;
            count=0;
            bool landed=Physics.Linecast(lip,tip,out var hit,1,QueryTriggerInteraction.Ignore);
            if(landed)tip=hit.point;
            var a=lip;
            float radius=.0048f;
            for(int i=1;i<=Segments;i++){
                float u=i/(float)Segments;
                var b=Vector3.Lerp(lip,tip,u)-lag*(phase*u*(1-u)*.65f);
                float r=.0016f+.0032f*(1-u)*(1-u);
                // Negative end radius asks the shader for a rounded pendant bead.
                if(i==Segments)r=-Mathf.Lerp(.0028f,.0054f,phase);
                Piece(a,radius,b,r);a=b;radius=r;
            }
            // Detached drops keep their momentum even when the head recoils or flips.
            if(phase>=1||(landed&&age>.15f)){
                ref var drop=ref drops[cursor];
                drop=new Drop{active=true,p=tip,velocity=velocity*.24f+Vector3.down*.72f};
                if(landed)Land(ref drop,hit);
                cursor=(cursor+1)%drops.Length;
                interval=.32f+.14f*Mathf.Repeat(cursor*.618f,1);
                age=0;
            }
            for(int i=0;i<drops.Length;i++){
                ref var d=ref drops[i];
                if(!d.active)continue;
                if(d.wet>0){
                    d.wet+=dt;
                    if(d.wet>=1.62f){d.active=false;continue;}
                    float size=.013f+.032f*Mathf.SmoothStep(0,1,d.wet/.15f);
                    Piece(d.p,-size,d.p,Mathf.Clamp01((1.62f-d.wet)*1.7f));
                    continue;
                }
                d.age+=dt;
                if(d.age>1.5f){d.active=false;continue;}
                var next=d.p+d.velocity*dt+.5f*Physics.gravity*dt*dt;
                d.velocity+=Physics.gravity*dt;
                if(Physics.Linecast(d.p,next,out hit,1,QueryTriggerInteraction.Ignore)){
                    Land(ref d,hit);
                    continue;
                }
                d.p=next;
                var axis=d.velocity.normalized;
                Piece(d.p-axis*.017f,.0005f,d.p+axis*.003f,-.005f);
            }
            props.SetVectorArray(Starts,starts);
            props.SetVectorArray(Ends,ends);
            particles.Draw(count,lip,props);
        }
        static void Land(ref Drop d,RaycastHit hit){
            d.active=hit.normal.y>.85f;
            d.p=hit.point+Vector3.up*.002f;
            d.wet=.001f;
        }
    }
}
