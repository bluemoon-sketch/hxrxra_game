using UnityEngine;

namespace Ponyeo {
    // World-space drops finish falling after the grab and its animated mesh are gone.
    internal sealed class SurgeonDrops : MonoBehaviour {
        const int Capacity=16; // CrawlerSaliva shader quad limit, including splashes.
        static readonly int Starts=Shader.PropertyToID("_StartRadius");
        static readonly int Ends=Shader.PropertyToID("_EndRadius");
        readonly Vector4[] starts=new Vector4[Capacity],ends=new Vector4[Capacity];
        struct Drop {
            public Vector3 position,velocity;
            public float age;
            public bool landed;
        }
        readonly Drop[] drops=new Drop[Capacity];
        int active,count;
        PatientParticles particles;
        Material material;
        MaterialPropertyBlock props;

        void Awake(){
            material=new Material(Resources.Load<Shader>("CrawlerSaliva"));
            material.SetVector("_Fluid",new Vector4(.19f,.094f,.083f,.68f));
            material.SetVector("_Glint",new Vector4(.63f,.73f,.81f,0));
            props=new MaterialPropertyBlock();
            particles=new PatientParticles(transform,material,Capacity);
        }
        internal void Emit(Vector3 position,Vector3 motion){
            if(active==Capacity)return;
            drops[active++]=new Drop{
                position=position,
                velocity=Vector3.ClampMagnitude(motion,2)*.26f+Vector3.down*.43f
            };
        }
        void Quad(Vector3 a,float ra,Vector3 b,float rb){
            starts[count]=new Vector4(a.x,a.y,a.z,ra);
            ends[count++]=new Vector4(b.x,b.y,b.z,rb);
        }
        void LateUpdate(){
            float dt=Time.deltaTime;
            if(dt<=0)return;
            count=0;
            for(int i=active-1;i>=0;i--){
                ref var d=ref drops[i];
                d.age+=dt;
                if(d.age>=1.6f){
                    drops[i]=drops[--active];
                    continue;
                }
                if(!d.landed){
                    var next=d.position+d.velocity*dt+Physics.gravity*(.5f*dt*dt);
                    d.velocity+=Physics.gravity*dt;
                    if(!Physics.Linecast(d.position,next,out var hit,1,QueryTriggerInteraction.Ignore)){
                        d.position=next;
                        var axis=d.velocity.normalized;
                        Quad(next-axis*.024f,.0017f,next+axis*.005f,-.0072f);
                        continue;
                    }
                    if(hit.normal.y<.85f){
                        drops[i]=drops[--active];
                        continue;
                    }
                    d.landed=true;
                    d.position=hit.point+Vector3.up*.002f;
                    d.age=0;
                }
                float radius=Mathf.SmoothStep(.009f,.045f,d.age/.13f);
                Quad(d.position,-radius,d.position,Mathf.Clamp01((1.6f-d.age)*2));
                // Reserve a quad for every drop still to be processed.
                if(d.age<.13f&&count+i+2<=Capacity){
                    float u=d.age/.13f;
                    var p=d.position+Vector3.up*(.09f*u*(1-u));
                    var side=new Vector3(.047f,0,.027f)*u;
                    for(int sign=-1;sign<=1;sign+=2){
                        var bead=p+side*sign;
                        Quad(bead,.002f,bead+Vector3.up*.006f,-.0032f);
                    }
                }
            }
            if(active==0){Destroy(gameObject);return;}
            props.SetVectorArray(Starts,starts);
            props.SetVectorArray(Ends,ends);
            particles.Draw(count,drops[0].position,props);
        }
        void OnDestroy(){
            particles?.Release();
            if(material)Destroy(material);
        }
    }
}
