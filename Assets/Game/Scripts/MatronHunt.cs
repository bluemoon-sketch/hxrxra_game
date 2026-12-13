using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        // UpdateGait selects Run only after the controller has actually moved at a sprint.
        internal bool RunningAudibly=>locomotion=="Run"&&!Busy&&!Crouched&&motor.enabled&&motor.isGrounded;
        internal float ContactRadius=>motor.radius+motor.skinWidth;
    }

    public sealed partial class HospitalTour {
        internal void ReportImpact(Vector3 point){
            if(!Entered||BlockInput||level!=0)return;
            foreach(var actor in floors[0].GetComponentsInChildren<WardMonster>())
                if(actor.voice==WardVoice.Matron&&actor.isActiveAndEnabled&&!actor.showcase)
                    actor.HearImpact(point);
        }
    }

    public sealed partial class WardMonster {
        const float RushSpeed=7.2f,CoilTime=.68f,RushInterval=8f;
        const float AlertRange=9f;
        float rushTimer,coil,rushLeft,brake,listen,outsideTime,restUntil;
        float MatronRunSpeed=>tour.player.runSpeed*.7f;
        internal bool IgnoresStrike=>voice==WardVoice.Matron&&(WindingUp||Charging||Biting);
        bool Resting=>Time.time<restUntil;
        Vector3 rushDir;
        public bool Charging=>rushLeft>0&&coil<=0;
        public bool WindingUp=>coil>0;
        const float PoundDuration=2f;
        readonly System.Collections.Generic.Queue<HospitalDoor> closedDoors=new();
        float doorTime=-1;

        Material veil,stains;
        GraphicsBuffer bindPoints;
        void PrepareVeil(){
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var skin=GetComponent<SkinnedMeshRenderer>();
            if(!skin)return;
            // Capture the unposed scan once. Both overlays follow the same vertex IDs
            // through skinning, even across the skirt's mixed hip, thigh and shin weights.
            var bind=new Mesh();
            skin.BakeMesh(bind);
            bindPoints=new GraphicsBuffer(GraphicsBuffer.Target.Structured,bind.vertexCount,12);
            bindPoints.SetData(bind.vertices);
            Destroy(bind);
            veil=new Material(Resources.Load<Shader>("MatronVeil"));
            veil.SetBuffer("_BindPoints",bindPoints);
            // Only the eyes emit light. Stains tint the lit uniform, retaining its folds and shadows.
            stains=new Material(veil);
            stains.SetBuffer("_BindPoints",bindPoints);
            stains.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.DstColor);
            stains.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.Zero);
            stains.SetFloat("_Uniform",1);
            skin.sharedMaterials=new[]{skin.sharedMaterial,stains,veil};
        }
        void UpdateMatronVeil(){
            if(!veil)return;
            float intensity=WindingUp||Charging||Biting?2.6f:Pursuing?1.65f:.73f;
            veil.SetFloat("_Glow",intensity*(1+.09f*Mathf.Sin(Time.time*5.3f)));
        }
        void OnDestroy(){
            bindPoints?.Dispose();
            if(veil)Destroy(veil);
            if(stains)Destroy(stains);
        }

        void SetLoungePatrol(){
            // Clockwise around the desk and chair, leaving the locker aisle and doors clear.
            Vector3 At(float x,float z)=>new(x,home.y,z);
            patrol=new[]{At(3.52f,26.39f),At(3.57f,28.54f),At(.63f,28.4f),
                At(-3.29f,28.4f),At(-3.24f,25.94f),At(.76f,25.94f),home};
        }
        void ResetHunt(){
            ClearDoors();
            waypoint=0;
            pushTime=listen=outsideTime=restUntil=0;
            CancelRush();
            rushTimer=RushInterval;
        }
        void CancelRush(){
            coil=rushLeft=brake=0;
        }
        internal void HearImpact(Vector3 point){
            if(!tour||Biting||(point-transform.position).sqrMagnitude>AlertRange*AlertRange)return;
            // A hit against the near face of a cabinet should be heard, including at its surface.
            var ear=transform.position+Vector3.up*1.4f;
            var end=Vector3.MoveTowards(point,ear,.06f);
            if(!Physics.Linecast(ear,end,1,QueryTriggerInteraction.Ignore)||Clear(tour.player.transform.position,1f))
                AlertMatron(tour.player.transform.position);
        }
        void AlertMatron(Vector3 source){
            if(!Pursuing){
                listen=rushLeft>0||Resting?0:.42f;
                rushTimer=RushInterval;
                path.Reset();
                Roar(true);
            }
            outsideTime=0;
            Track(source);
        }
        bool SeesDuringHunt()=>Pursuing&&InAlertRange(tour.player.transform.position)
            &&InSight(tour.player.transform.position,tour.player.Crouched?.72f:1.02f,true);

        void EndHunt(bool finishRush=false){
            ClearDoors();
            Pursuing=false;
            listen=outsideTime=idle=0;
            if(!finishRush)CancelRush();
            rushTimer=RushInterval;
            path.Reset();
            for(int i=0;i<patrol.Length;i++)
                if(Flat(patrol[i]-transform.position).sqrMagnitude<Flat(patrol[waypoint]-transform.position).sqrMagnitude)
                    waypoint=i;
        }
        void UpdateAlert(float dt){
            rushTimer-=dt;
            var target=tour.player.transform.position;
            // Only initial detection needs sound. Occlusion, facing and gait cannot break a lock.
            if(Pursuing){
                if(InAlertRange(target))AlertMatron(target);
                else if((outsideTime+=dt)>=5f)EndHunt(finishRush:true);
            }else if(HeardRun())AlertMatron(target);
        }
        bool InAlertRange(Vector3 p)=>Flat(p-transform.position).sqrMagnitude<=AlertRange*AlertRange;
        bool HeardRun(){
            var p=tour.player;
            return tour.Entered&&p.RunningAudibly&&InAlertRange(p.transform.position)
                &&Clear(p.transform.position,1f);
        }
        bool TouchingPlayer(){
            var p=tour.player;
            var delta=p.transform.position-transform.position;
            // The two controller skins can stop a patrol before the bare radii overlap.
            float reach=body.radius+body.skinWidth+p.ContactRadius+.01f;
            return !p.Jumping&&Mathf.Abs(delta.y)<.45f&&Flat(delta).sqrMagnitude<=reach*reach&&Clear(p.transform.position,.84f);
        }
        void CatchPlayer(){
            CancelRush();
            AlertMatron(tour.player.transform.position);
            tour.StartCoroutine(tour.MatronBite(this));
        }

        internal void DoorClosed(HospitalDoor door,float playerSide){
            if(door.transform.InverseTransformPoint(transform.position).z*playerSide>=0||closedDoors.Contains(door))return;
            closedDoors.Enqueue(door);
            path.Reset();
        }
        void StopPounding(){
            if(doorTime>=0&&throat.clip==doorKnocks)throat.Stop();
            doorTime=-1;
        }
        void ClearDoors(){
            StopPounding();
            closedDoors.Clear();
        }
        bool FollowClosedDoors(float dt){
            while(closedDoors.Count>0){
                var door=closedDoors.Peek();
                if(!tour.CanMatronOpen(door)){
                    closedDoors.Dequeue();
                    StopPounding();
                    path.Reset();
                    continue;
                }
                if(door.OpeningByMatron){Play("Idle");return true;}
                var frame=door.transform;
                float side=Mathf.Sign(frame.InverseTransformPoint(transform.position).z);
                var facing=-side*frame.forward;
                var mark=frame.position-facing*.59f;
                if(Flat(mark-transform.position).sqrMagnitude>.0144f||!Clear(mark,1f)){
                    StopPounding();
                    MoveToward(mark,dt);
                    return true;
                }
                Play("Idle",.06f);
                Turn(facing,dt);
                if(Vector3.Dot(transform.forward,facing)<.95f)return true;
                if(doorTime<0){
                    QuietRoar();
                    fading=false;
                    throat.clip=doorKnocks;
                    throat.pitch=doorKnocks.length/PoundDuration;
                    throat.volume=1;
                    throat.Play();
                    doorTime=0;
                }else if((doorTime+=dt)>=PoundDuration){
                    StopPounding();
                    throat.pitch=1;
                    tour.PushDoor(door,side,throat);
                }
                return true;
            }
            return false;
        }

        bool HuntByEar(float dt){
            if(!tour.Entered||Resting){Play("Idle");return true;}
            if(rushLeft>0){AdvanceRush(dt);return true;}
            if(TouchingPlayer()){CatchPlayer();return true;}
            if(Pursuing&&FollowClosedDoors(dt))return true;
            if(brake>0){brake=Mathf.Max(0,brake-dt);return true;}
            if(listen>0){
                listen=Mathf.Max(0,listen-dt);
                Turn(Flat(lastSeen-transform.position),dt);
                Play("Idle",.07f);
                return true;
            }
            if(rushTimer<=0){
                // Time from one wind-up to the next includes the dash and the braking animation.
                if(PlanRush()){
                    rushTimer=RushInterval;
                    idle=0;
                    path.Reset();
                    Play("Idle",.05f);
                    MatronCry(true);
                    return true;
                }
                rushTimer=.25f;
            }
            return false;
        }

        float ClearLane(Vector3 direction,float length){
            var start=transform.position;
            float r=body.radius+.035f;
            if(Physics.CapsuleCast(start+Vector3.up*(r+.05f),start+Vector3.up*(body.height-r),r,
                direction,out var hit,length,1,QueryTriggerInteraction.Ignore))return hit.distance-.06f;
            return length;
        }
        bool PlanRush(){
            var start=transform.position;
            if(Pursuing){
                // Commit to the last known position. Dodging during the wind-up works.
                var toSound=Flat(lastSeen-start);
                if(toSound.sqrMagnitude<.04f)return false;
                var dir=toSound.normalized;
                float range=ClearLane(dir,Mathf.Min(7.2f,toSound.magnitude+.55f));
                if(range<.58f)return false;
                rushDir=dir;
                rushLeft=range;
                coil=CoilTime;
                return true;
            }
            // Before detection sample only room geometry, never the player's position.
            var room=new Rect(-4.19f,25.58f,8.38f,3.88f);
            if(!room.Contains(new Vector2(start.x,start.z)))return false;
            float yaw=Random.Range(0,360f);
            for(int i=0;i<12;i++){
                var direction=Quaternion.Euler(0,yaw+137.51f*i,0)*Vector3.forward;
                float length=Random.Range(2.75f,4.4f);
                float Limit(float value,float step,float min,float max)=>Mathf.Abs(step)<.001f?float.PositiveInfinity:
                    ((step>0?max:min)-value)/step;
                length=Mathf.Min(length,Limit(start.x,direction.x,room.xMin,room.xMax));
                length=Mathf.Min(length,Limit(start.z,direction.z,room.yMin,room.yMax));
                if(length<1.85f)continue;
                length=ClearLane(direction,length);
                if(length<1.85f)continue;
                rushDir=direction;
                rushLeft=length;
                coil=CoilTime;
                return true;
            }
            return false;
        }
        void AdvanceRush(float dt){
            if(coil>0){
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(rushDir),455*dt);
                coil=Mathf.Max(0,coil-dt);
                if(coil<=0){
                    if(TouchingPlayer()){CatchPlayer();return;}
                    Play("Run",.04f,true);clips["Run"].speed=RushSpeed/RunSpeed;
                }
                return;
            }
            // Short substeps also catch contact on frames longer than a capsule diameter.
            float travel=Mathf.Min(rushLeft,RushSpeed*dt);
            while(travel>.0001f){
                float step=Mathf.Min(.18f,travel);
                var before=transform.position;
                body.Move(rushDir*step+Vector3.down*(step*.12f));
                travel-=step;rushLeft-=step;
                if(TouchingPlayer()){CatchPlayer();return;}
                if(Vector3.Dot(transform.position-before,rushDir)<step*.6f){rushLeft=0;break;}
            }
            if(rushLeft<.001f){
                rushLeft=0;cooldown=brake=.86f;
                Play("Idle",.09f);
            }
        }

        // Sample the hands in shoulder space on top of the baked foot cycle.
        void PoseBlindHunt(){
            if(!tour||tour.BlockInput||!tour.Entered||recover>0||Time.deltaTime<=0)return;
            BindUpperBody();
            if(doorTime>=0){
                // Two pairs of blows, timed to the four transients in PharmacyKnocks.
                float Beat(float at)=>Mathf.Clamp01(1-Mathf.Abs(doorTime-at)/.17f);
                float hit=Beat(.04f)+Beat(.38f)+Beat(1.10f)+Beat(1.43f);
                chestJoint.localRotation*=Quaternion.Euler(-5+28*hit,0,6);
                headJoint.localRotation*=Quaternion.Euler(-10-16*hit,0,9);
                for(int i=0;i<2;i++){
                    var hand=new Vector3(i==0?.08f:-.08f,.18f-.21f*hit,.22f+.38f*hit);
                    Grip(i,shoulders[i].position+transform.TransformDirection(hand),1);
                }
                return;
            }
            float t=Time.time;
            float load=coil>0?Mathf.SmoothStep(0,1,1-coil/CoilTime):0;
            float dash=Charging?1:0;
            float stop=Mathf.SmoothStep(0,1,brake/.86f);
            float listening=Mathf.Sin(Mathf.PI*listen/.42f);
            float sway=Mathf.Sin(t*2.7f);
            float twitch=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*3.9f)),16);
            float reach=Mathf.Clamp01(load+dash+stop);
            chestJoint.localRotation*=Quaternion.Euler(11+6*sway+23*load+18*dash+29*stop-9*listening,
                9*sway-32*load,7+5*sway-14*stop);
            headJoint.localRotation*=Quaternion.Euler(-14-18*twitch-24*dash+21*load,
                -16*sway+27*twitch+38*listening,18+9*sway+19*listening-32*dash);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                float sweep=Mathf.Sin(t*2.2f+i*2.1f);
                var hand=new Vector3(sign*(.08f+.14f*sweep),i==0?-.05f+.12f*sway:-.39f+.14f*sweep,i==0?.55f:.29f);
                hand=Vector3.Lerp(hand,new Vector3(.28f*sign,-.3f,-.33f),load);
                hand=Vector3.Lerp(hand,new Vector3(sign*.08f,-.07f,.69f),dash);
                hand=Vector3.Lerp(hand,new Vector3(sign*.31f,-.46f,.22f),stop);
                if(i==1)hand=Vector3.Lerp(hand,new Vector3(-.04f,.17f,.1f),listening);
                Grip(i,shoulders[i].position+transform.TransformDirection(hand),.83f+.17f*reach);
                wrists[i].localRotation*=Quaternion.Euler(24*sweep,6*sign,19*sign);
            }
        }
    }
}
