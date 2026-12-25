using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        const float PoundDuration=4.5f,KnockCycle=PoundDuration/2;
        bool HuntsByRoom=>voice is WardVoice.Matron or WardVoice.WardPatient;
        const float OpenDoorDetectionRange=6.5f;
        float SearchDuration=>HuntsByRoom?(retraceDoor?7f:9f):10f;
        const float IntermediateSeconds=.5f,LastDoorSeconds=3f;
        readonly List<(HospitalDoor door,float side)> closedDoors=new();
        readonly Stack<Vector3> wayBack=new();
        float stalledAtDoor;
        float doorTime=-1;
        bool coveredEntry,missedLockerEntry;
        enum Sweep { None, Approach, Enter, Trail, Search, Retrace, Exit, Return }
        Sweep sweep;
        const float ReturnSpeedMultiplier=2f;
        float TrackingRange=>PursuitSight+(voice==WardVoice.Crawler?1.5f:2f);
        bool retraceDoor;
        internal bool SearchingForPlayer=>sweep is Sweep.Approach or Sweep.Enter or Sweep.Trail or Sweep.Search;
        bool ReturningToPatrol=>sweep is Sweep.Retrace or Sweep.Exit or Sweep.Return;
        Vector3 patrolOrigin,threshold,inward,inside,scanPoint;
        float sweepTime,scanTime;
        int scanIndex;

        // Sample every pursuer on E, before the automatic walk to the locker.
        // A monster may finish forcing the door while that animation plays.
        internal void CheckShelterCover(bool sameRoom){
            coveredEntry=false;
            if(!Pursuing||(HuntsByRoom&&sameRoom))return;
            // Hiding can start before the next pursuit update has found a detour.
            path.Reset();
            if(closedDoors.Count==0){
                path.Next(transform.position,tour.player.transform.position,tour,closedDoors);
            }else{
                // Check for an unrecorded last door beyond the known crossings.
                var (last,side)=closedDoors[closedDoors.Count-1];
                if(last&&tour.CanMonsterOpen(last)){
                    var beyond=last.transform.position-last.transform.forward*side*.7f;
                    var remaining=new List<(HospitalDoor door,float side)>();
                    path.Next(beyond,tour.player.transform.position,tour,remaining);
                    closedDoors.AddRange(remaining);
                }
            }
            path.Reset();
            bool blocked=false;
            foreach(var entry in closedDoors){
                if(!tour.CanMonsterOpen(entry.door)||entry.door.OpeningByMonster)continue;
                blocked=true;
                break;
            }
            if(!blocked){
                // Freeze the trail at the moment of input, before the automatic walk.
                var trail=tour.player.transform.position;
                float distance=Flat(trail-transform.position).magnitude;
                if(HuntsByRoom){
                    // Sample on E, not after the automatic step into the cabinet.
                    if((distance<=OpenDoorDetectionRange||Mathf.Approximately(distance,OpenDoorDetectionRange))
                        &&tour.SoundPathOpen(transform.position))return;
                }else if(distance<=TrackingRange)return;
                closedDoors.Clear();
                StopPounding();
                lastSeen=trail;
            }
            coveredEntry=true;
            BeginSweep(blocked?Sweep.Approach:Sweep.Trail);
        }
        void BeginSweep(Sweep next,bool missedEntry=false){
            missedLockerEntry=missedEntry;
            Pursuing=attacking=contact=false;
            idle=listen=stalledAtDoor=sweepTime=0;
            path.Reset();
            CancelRush();
            QuietRoar();
            sweep=next;
        }
        internal void CompleteShelterEntry()=>coveredEntry=false;

        internal void DoorClosed(HospitalDoor door,float playerSide){
            var approach=transform.position;
            foreach(var entry in closedDoors){
                if(entry.door==door)return;
                if(entry.door)approach=entry.door.transform.position-entry.side*entry.door.transform.forward*.4f;
            }
            if(door.transform.InverseTransformPoint(approach).z*playerSide>=0)return;
            closedDoors.Add((door,-playerSide));
            CancelRush();
            path.Reset();
        }
        void StopPounding(){
            if(doorTime>=0){
                if(pounding){pounding.Stop();pounding.loop=false;}
                if(throat)throat.Stop();
            }
            doorTime=-1;
        }
        void ClearDoors(){
            StopPounding();
            closedDoors.Clear();
            wayBack.Clear();
            stalledAtDoor=0;
            coveredEntry=false;
            sweep=Sweep.None;
        }
        void BeginPounding(){
            QuietRoar();
            if(!pounding){
                pounding=gameObject.AddGameAudio();
                pounding.playOnAwake=false;
                pounding.spatialBlend=.88f;
                pounding.rolloffMode=AudioRolloffMode.Linear;
                pounding.minDistance=7;
                pounding.maxDistance=21;
                pounding.dopplerLevel=0;
                pounding.clip=Resources.Load<AudioClip>("Foley/PharmacyKnocks");
            }
            // Play two full cycles so the impacts keep their attack at the longer duration.
            pounding.pitch=pounding.clip.length/KnockCycle;
            pounding.loop=true;
            pounding.Play();
            doorTime=0;
            if(attacks[nextAttack])Vocalize(true);
        }
        void PosePounding(){
            BindUpperBody();
            // Match the two pairs of impacts to the playback rate of the door track.
            float sourceTime=Mathf.Repeat(doorTime,KnockCycle)*pounding.pitch;
            float Beat(float at)=>Mathf.Clamp01(1-Mathf.Abs(sourceTime-at)/.14f);
            float hit=Beat(.033f)+Beat(.31f)+Beat(.90f)+Beat(1.17f);
            chestJoint.localRotation*=Quaternion.Euler(-5+28*hit,0,6);
            headJoint.localRotation*=Quaternion.Euler(-10-16*hit,0,9);
            for(int i=0;i<2;i++){
                var hand=new Vector3(i==0?.08f:-.08f,.18f-.21f*hit,.22f+.38f*hit);
                Grip(i,shoulders[i].position+transform.TransformDirection(hand),1);
            }
        }

        void ApproachDoor(Vector3 point,float dt){
            var before=transform.position;
            // A later door may be known while a door on the way to it was missed.
            MoveToward(point,dt,true);
            if(Flat(transform.position-before).magnitude>dt*.1f)stalledAtDoor=0;
            else if(sweep==Sweep.Approach&&(stalledAtDoor+=dt)>4){
                closedDoors.Clear();
                path.Reset();
                sweep=Sweep.Return;
                sweepTime=stalledAtDoor=0;
            }
        }

        bool FollowClosedDoors(float dt){
            var (door,side)=closedDoors[0];
            if(door&&door.OpeningByMonster){
                StopPounding();Play("Idle");return true;
            }
            if(!tour.CanMonsterOpen(door)){
                if(door&&door.Open&&closedDoors.Count>1){
                    // Walk through the open leaves before turning toward the next room.
                    var center=door.transform.position;
                    var forward=-side*door.transform.forward;
                    var beyond=center+forward*1.28f;
                    if(Vector3.Dot(transform.position-center,forward)<1.12f){
                        ApproachDoor(beyond,dt);
                        return true;
                    }
                    wayBack.Push(center-forward*.82f);
                    wayBack.Push(beyond);
                }
                closedDoors.RemoveAt(0);
                stalledAtDoor=0;
                StopPounding();
                path.Reset();
                if(door&&door.Open&&closedDoors.Count==0){
                    threshold=door.transform.position;
                    inward=-side*door.transform.forward;
                    if(sweep==Sweep.Approach){
                        idle=listen=0;
                        // Clear both leaves before a wide monster tries to turn sideways.
                        float depth=ClearLane(inward,3f)-Flat(transform.position-threshold).magnitude;
                        inside=threshold+inward*Mathf.Clamp(depth-.12f,.65f,1.85f);
                        sweep=Sweep.Enter;
                        sweepTime=0;
                    }else Track(threshold+inward*1.35f);
                }
                if(closedDoors.Count==0&&sweep==Sweep.Approach){
                    sweep=Sweep.Return;
                    sweepTime=0;
                }
                return closedDoors.Count>0;
            }
            var facing=-side*door.transform.forward;
            var mark=door.transform.position-facing*Mathf.Max(.59f,body.radius+.15f);
            if(Flat(mark-transform.position).sqrMagnitude>.0144f||!Clear(mark,1f)){
                StopPounding();
                ApproachDoor(mark,dt);
                return true;
            }
            stalledAtDoor=0;
            Play("Idle",.06f);
            Turn(facing,dt);
            if(Vector3.Dot(transform.forward,facing)<.95f)return true;
            if(doorTime<0)BeginPounding();
            else{
                float previous=doorTime;
                doorTime+=dt;
                if(previous<KnockCycle&&doorTime>=KnockCycle&&attacks[nextAttack])Vocalize(true);
                // The hiding timings include the swing. Ordinary pursuit keeps 4.5s of blows.
                float swing=door.SwingDuration,wait=PoundDuration;
                if(sweep==Sweep.Approach){
                    bool last=closedDoors.Count==1;
                    if(!last)swing=.22f;
                    wait=(last?LastDoorSeconds:IntermediateSeconds)-swing;
                }
                if(doorTime>=wait||Mathf.Approximately(doorTime,wait)){
                    StopPounding();
                    pounding.pitch=1;
                    tour.PushDoor(door,side,pounding,swing);
                }
            }
            return true;
        }

        void StartSearch(bool fromDoor){
            retraceDoor=fromDoor;
            sweep=Sweep.Search;
            sweepTime=scanTime=0;
            scanIndex=0;
            path.Reset();
        }
        // Pick a short walk into clear space rather than toward a locker.
        void ScanDirection(){
            var side=Vector3.Cross(Vector3.up,inward);
            float sign=scanIndex++%2==0?1:-1;
            var pos=transform.position;
            float best=0;
            scanPoint=pos;
            for(int i=0;i<4;i++){
                var aim=i switch{
                    0=>threshold+inward*(scanIndex%2==0?1.5f:3.2f)+side*(sign*1.85f),
                    1=>threshold+inward*3.5f,
                    2=>inside-side*(sign*1.7f),
                    _=>inside
                };
                var dir=Flat(aim-pos);
                float room=ClearLane(dir.normalized,Mathf.Min(1.75f,dir.magnitude))-.1f;
                if(room<=best)continue;
                best=room;
                scanPoint=pos+dir.normalized*room;
                if(best>1.1f)break;
            }
            scanTime=2.5f;
        }
        internal void NoticeLockerExit(){
            // Sample when the locker starts opening, even on the last frame of the search.
            if(sweep is Sweep.Enter or Sweep.Search || (sweep==Sweep.Trail&&missedLockerEntry))ResumePursuit();
        }
        void ResumePursuit(){
            path.Reset();
            var target=tour.player.transform.position;
            if(voice==WardVoice.Matron)AlertMatron(target);
            else Track(target);
        }
        bool SweepRoom(float dt){
            if(!tour.BlockMonsters&&!tour.BeyondFirstFloor&&!(Upper&&ReturningToPatrol)){
                var p=tour.player;
                bool found=voice==WardVoice.Matron?HeardRun()||TouchingPlayer():
                    InSight(p.transform.position,p.Crouched?.72f:1.02f,false);
                if(found){
                    ResumePursuit();
                    return false;
                }
            }
            sweepTime+=dt;
            if(sweep==Sweep.Trail){
                // Search the last known area, never the exact cabinet. If the route
                // becomes blocked, search from the closest reachable spot instead.
                var delta=Flat(lastSeen-transform.position);
                if(sweepTime<60&&stalledAtDoor<4&&(delta.sqrMagnitude>1.8f*1.8f||!Clear(lastSeen,1f))){
                    var before=transform.position;
                    MoveToward(lastSeen,dt);
                    stalledAtDoor=Flat(transform.position-before).magnitude>dt*.1f?0:stalledAtDoor+dt;
                    return true;
                }
                inside=transform.position;
                inward=delta.sqrMagnitude>.01f?-delta.normalized:-transform.forward;
                threshold=inside-inward*1.5f;
                StartSearch(false);
            }
            if(sweep==Sweep.Search){
                if(sweepTime<SearchDuration){
                    if((scanTime-=dt)<=0)ScanDirection();
                    if(scanTime>.65f&&Flat(scanPoint-transform.position).magnitude>.14f)MoveToward(scanPoint,dt);
                    else{
                        Play("Idle");
                        Turn(Quaternion.AngleAxis(scanIndex%2==0?-68:68,Vector3.up)*inward,dt);
                    }
                    return true;
                }
                sweep=retraceDoor?Sweep.Retrace:Sweep.Return;sweepTime=0;path.Reset();
            }
            Vector3 goal=sweep switch{
                Sweep.Enter or Sweep.Retrace=>inside,
                Sweep.Exit=>threshold-inward*1.05f,
                _=>wayBack.Count>0?wayBack.Peek():patrolOrigin
            };
            if(Flat(goal-transform.position).magnitude>.17f&&sweepTime<(sweep==Sweep.Return?60:8)){
                MoveToward(goal,dt);
                return true;
            }
            path.Reset();sweepTime=0;
            if(sweep==Sweep.Enter){
                StartSearch(true);
            }else if(sweep==Sweep.Retrace)sweep=Sweep.Exit;
            else if(sweep==Sweep.Exit)sweep=Sweep.Return;
            else if(wayBack.Count>0)wayBack.Pop();
            else{
                sweep=Sweep.None;idle=.6f;Play("Idle");
                rushTimer=RushInterval;
            }
            return true;
        }
    }
}
