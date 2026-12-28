using UnityEngine;

namespace Ponyeo {
    // Every swept sample represents the same interval of exposure, independent of render FPS.
    internal sealed class WardBile : MonoBehaviour {
        // Match the buffer sizes and quad layout in WardBile.shader.
        internal const float Range=6.8f;
        const int Count=48, Spray=32, Sectors=32;
        const float StainRadius=1.48f, DryTime=1.45f;
        internal const float Duration=.9f;
        const float Interval=Duration/Count,Speed=8.3f,Gravity=9.8f,Radius=.117f;
        struct Glob {
            public Vector3 position,velocity;
            public float age,splash,flight;
        }
        readonly Glob[] blobs=new Glob[Count];
        readonly Vector4[] points=new Vector4[Count],speeds=new Vector4[Count];
        readonly Vector4[] rim=new Vector4[Sectors];
        WardMonster owner;
        HospitalTour scene;
        Transform head;
        Collider bed;
        RaycastHit[] crossings;
        AudioClip sound;
        Vector3 origin,direction;
        float damagePerSecond,time,distance,landed,lastWet;
        int emitted;
        bool playedImpact,finished;
        Material liquid;
        PatientParticles particles;

        internal static void Launch(WardMonster actor,Transform face,float damage,AudioClip sound,Collider bed,float aimDistance){
            var go=new GameObject("IV discharge");
            go.transform.SetParent(actor.transform.parent,false);
            var stream=go.AddComponent<WardBile>();
            stream.owner=actor;stream.scene=actor.tour;stream.head=face;
            stream.damagePerSecond=damage/Duration;stream.sound=sound;
            stream.bed=bed;
            if(bed)stream.crossings=new RaycastHit[8];
            stream.origin=actor.transform.position;
            stream.direction=actor.transform.forward;
            stream.liquid=new Material(Resources.Load<Shader>("WardBile"));
            stream.particles=new PatientParticles(go.transform,stream.liquid,Sectors+Count*Spray);
            // Only the bearing tracks. Retreating must not stretch the arc over the bed.
            float depth=bed?aimDistance:Vector3.Dot(stream.scene.player.transform.position-stream.origin,stream.direction);
            stream.distance=Mathf.Clamp(depth,bed?1f:2f,Range);
        }

        void Emit(int i,Vector3 aim){
            var pos=head.TransformPoint(0,.077f,.125f);
            float flight=Mathf.Max(.1f,(distance-Vector3.Dot(pos-origin,aim))/Speed);
            // Give the stream enough hang time to crest above the 1.11 m rail.
            if(bed)flight=Mathf.Max(flight,.54f);
            var target=origin+aim*distance+Vector3.up*(bed?1.12f:.235f);
            var vel=(target-pos)/flight+Vector3.up*(Gravity*flight*.5f+.083f*Mathf.Sin(i*.73f))
                +Vector3.Cross(Vector3.up,aim)*(.105f*Mathf.Sin(i*.43f));
            blobs[i]=new Glob{position=pos,velocity=vel,flight=flight};
        }

        // A single cosmetic wet patch for the volley. Trim the fan to nearby walls and doors.
        void WetFloor(Vector3 point){
            if(landed>0){lastWet=time;return;}
            if(!Physics.Raycast(point+Vector3.up*.12f,Vector3.down,out var floor,1.55f,1,
                QueryTriggerInteraction.Ignore)||floor.normal.y<.9f)return;
            var stain=floor.point+Vector3.up*.014f;
            landed=lastWet=time;
            for(int j=0;j<Sectors;j++){
                float angle=j*(2*Mathf.PI/Sectors);
                Vector3 dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float reach=StainRadius;
                if(Physics.Raycast(stain+Vector3.up*.09f,dir,out var wall,reach,1,
                    QueryTriggerInteraction.Ignore))reach=Mathf.Max(0,wall.distance-.025f);
                rim[j]=dir*(reach/StainRadius);
            }
            liquid.SetVectorArray("_Rim",rim);
            liquid.SetVector("_Stain",new Vector4(stain.x,stain.y,stain.z,StainRadius));
        }
        bool Impact(Vector3 pos,Vector3 step,out RaycastHit hit){
            const int mask=1|(1<<9);
            if(!bed)return Physics.SphereCast(pos,Radius,step.normalized,out hit,step.magnitude,
                mask,QueryTriggerInteraction.Ignore);
            // Ignore only the invisible top of this bed's seal. Keep the first real
            // collision, including the player, a door or a cart in the same step.
            int count=Physics.SphereCastNonAlloc(pos,Radius,step.normalized,crossings,step.magnitude,
                mask,QueryTriggerInteraction.Ignore);
            hit=default;
            float nearest=float.PositiveInfinity;
            for(int i=0;i<count;i++){
                var h=crossings[i];
                // A cast starting inside a seal can report a zero contact point.
                if(h.collider==bed&&pos.y+step.normalized.y*h.distance>bed.transform.position.y+1.11f)continue;
                if(h.distance>=nearest)continue;
                hit=h;
                nearest=h.distance;
            }
            return hit.collider;
        }
        void Advance(ref Glob drop,float dt){
            if(drop.splash>0){drop.splash+=dt;return;}
            drop.age+=dt;
            var step=(drop.velocity-Vector3.up*(.5f*Gravity*dt))*dt;
            drop.velocity.y-=Gravity*dt;
            if(step.sqrMagnitude<.00000001f)return;
            if(Impact(drop.position,step,out var impact)){
                drop.position=impact.point+impact.normal*.04f;
                drop.velocity=impact.normal;
                drop.splash=.001f;
                bool player=impact.collider.gameObject==scene.player.gameObject;
                if(player||impact.normal.y>.85f)WetFloor(drop.position);
                if(player&&scene.player.BileContact(damagePerSecond*Interval,playedImpact?null:sound,firstContact:!playedImpact))
                    playedImpact=true;
            }else drop.position+=step;
        }
        void LateUpdate(){
            if(!scene||scene.level!=1||scene.MonsterSequence){Destroy(gameObject);return;}
            float dt=Time.deltaTime;
            time+=dt;
            if(!finished&&emitted<Count&&(!head||!owner||!owner.isActiveAndEnabled||owner.Motion!="AttackRetch"||
                (Physics.Linecast(origin+Vector3.up,head.position,out var obstruction,1,QueryTriggerInteraction.Ignore)
                 &&obstruction.collider!=bed)))finished=true;
            int previous=emitted;
            if(!finished&&emitted<Count){
                // Sample the turn at each release, including multiple drops in a single frame.
                // Drops already in flight keep their own velocity.
                var facing=owner.transform.forward;
                while(emitted<Count&&time>=emitted*Interval){
                    float u=Mathf.InverseLerp(time-dt,time,emitted*Interval);
                    Emit(emitted,Vector3.Slerp(direction,facing,u));
                    emitted++;
                }
                direction=facing;
            }
            int visible=0;
            for(int i=0;i<emitted;i++){
                ref var d=ref blobs[i];
                if(d.age>1.18f||d.splash>.51f)continue;
                Advance(ref d,i<previous?dt:time-i*Interval);
                // Keep the seed stable as older splashes expire. Fraction stores half the flight progress.
                points[visible]=new Vector4(d.position.x,d.position.y,d.position.z,i+.5f*Mathf.Clamp01(d.age/d.flight));
                speeds[visible++]=new Vector4(d.velocity.x,d.velocity.y,d.velocity.z,d.splash);
            }
            bool wet=landed>0&&time-lastWet<DryTime;
            if(visible==0&&!wet){Destroy(gameObject);return;}
            liquid.SetVector("_Spread",new Vector4(time-landed,wet?1-(time-lastWet)/DryTime:0,0,0));
            if(visible>0){
                liquid.SetVectorArray("_Globs",points);
                liquid.SetVectorArray("_Velocity",speeds);
            }
            particles.Draw(Sectors+visible*Spray,origin+direction*4);
        }
        void OnDisable(){
            particles?.Release();
            if(liquid)Destroy(liquid);
            if(gameObject.activeSelf&&!gameObject.activeInHierarchy)Destroy(gameObject);
        }
    }
}
