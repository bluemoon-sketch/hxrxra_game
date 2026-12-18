using UnityEngine;

namespace Ponyeo {
    // Each visible glob owns a swept sphere. Droplets from one stream share one damage event.
    internal sealed class WardBile : MonoBehaviour {
        const int Count=19;
        const float Interval=.019f,Speed=8.3f,Gravity=9.8f;
        struct Glob {
            public Vector3 position,velocity;
            public float radius,age,splash;
        }
        readonly Glob[] blobs=new Glob[Count];
        readonly Vector4[] points=new Vector4[Count],speeds=new Vector4[Count];
        WardMonster owner;
        HospitalTour scene;
        Transform head;
        AudioClip sound;
        Vector3 origin,direction;
        float damage,time,distance;
        int emitted;
        bool hit,finished;
        Material liquid;

        internal static void Launch(WardMonster actor,Transform face,float damage,AudioClip sound){
            var go=new GameObject("IV discharge");
            go.transform.SetParent(actor.transform.parent,false);
            var stream=go.AddComponent<WardBile>();
            stream.owner=actor;stream.scene=actor.tour;stream.head=face;
            stream.damage=damage;stream.sound=sound;
            stream.origin=actor.transform.position;
            stream.direction=actor.transform.forward;
            stream.liquid=new Material(Resources.Load<Shader>("WardBile"));
            // Aim once. Lateral movement after the wind-up does not bend the stream.
            stream.distance=Mathf.Clamp(Vector3.Dot(stream.scene.player.transform.position-stream.origin,
                stream.direction),2.35f,6.8f);
        }

        void Emit(int i){
            var pos=head.TransformPoint(0,-.026f,.091f);
            float flight=(distance-Vector3.Dot(pos-origin,direction))/Speed;
            float up=(1.03f-pos.y)/flight+Gravity*flight*.5f;
            var vel=direction*Speed+Vector3.up*(up+.26f*Mathf.Sin(i*1.75f))
                +owner.transform.right*(.135f*Mathf.Sin(i*3.5f));
            float r=.138f+.026f*Mathf.Sin(i*2.17f);
            blobs[i]=new Glob{position=pos,velocity=vel,radius=r};
        }
        void Advance(ref Glob drop,float dt){
            if(drop.splash>0){drop.splash+=dt;return;}
            drop.age+=dt;
            var step=(drop.velocity-Vector3.up*(.5f*Gravity*dt))*dt;
            drop.velocity.y-=Gravity*dt;
            if(Physics.SphereCast(drop.position,drop.radius,step.normalized,out var impact,step.magnitude,
                1|(1<<9),QueryTriggerInteraction.Ignore)){
                drop.position=impact.point+impact.normal*.04f;
                drop.velocity=impact.normal;
                drop.splash=.001f;
                if(!hit&&impact.collider.gameObject==scene.player.gameObject){
                    hit=true;
                    scene.player.UpperImpact(owner,sound,damage,false);
                }
            }else drop.position+=step;
        }
        void LateUpdate(){
            if(!scene||scene.level!=1||scene.InSequence||scene.Hidden){Destroy(gameObject);return;}
            float dt=Time.deltaTime;
            time+=dt;
            if(!owner||!owner.isActiveAndEnabled||owner.Motion!="AttackRetch")finished=true;
            int previous=emitted;
            while(!finished&&emitted<Count&&time>=emitted*Interval)Emit(emitted++);
            int visible=0;
            for(int i=0;i<emitted;i++){
                ref var d=ref blobs[i];
                if(d.age>1.18f||d.splash>.34f)continue;
                Advance(ref d,i<previous?dt:time-i*Interval);
                points[visible]=new Vector4(d.position.x,d.position.y,d.position.z,d.radius);
                speeds[visible++]=new Vector4(d.velocity.x,d.velocity.y,d.velocity.z,d.splash);
            }
            if(visible==0){Destroy(gameObject);return;}
            liquid.SetVectorArray("_Globs",points);
            liquid.SetVectorArray("_Velocity",speeds);
            var draw=new RenderParams(liquid){camera=scene.player.view,worldBounds=new Bounds(origin+direction*4,Vector3.one*15)};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,visible*9*6);
        }
        void OnDisable(){if(liquid)Destroy(liquid);Destroy(gameObject);}
    }
}
