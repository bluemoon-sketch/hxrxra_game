using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    // The lobby is flat. Sweep the controller first, and only search for a detour
    // when a bench, the counter or a door actually blocks the direct route.
    sealed class WardPath {
        const int Width=81,Depth=106,Count=Width*Depth;
        const float Cell=.4f;
        readonly float Radius;
        readonly Vector3 bottom,top;
        readonly System.Predicate<Vector3> permitted;
        readonly System.Func<Vector3,Vector3,bool> crossesBoundary;
        public WardPath(float radius,float height,System.Predicate<Vector3> permitted=null,
            System.Func<Vector3,Vector3,bool> crossesBoundary=null){
            this.crossesBoundary=crossesBoundary;
            this.permitted=permitted;
            Radius=radius+.015f;
            bottom=Vector3.up*(Radius+.06f);
            top=Vector3.up*Mathf.Max(bottom.y,height-Radius);
        }
        static readonly int[] Directions={1,-1,Width,-Width};
        readonly int[] from=new int[Count],queue=new int[Count];
        Vector3 next;
        float refresh;
        public void Reset()=>refresh=0;
        static Vector3 World(int index)=>new((index%Width-40)*Cell,0,(index/Width)*Cell);
        bool Blocked(Vector3 start,Vector3 end){
            // Direct paths and shortcuts can bypass the grid's permitted-cell check.
            if(crossesBoundary!=null&&crossesBoundary(start,end))return true;
            var delta=end-start;
            return delta.sqrMagnitude>.001f&&Physics.CapsuleCast(start+bottom,start+top,
                Radius,delta.normalized,delta.magnitude,1,QueryTriggerInteraction.Ignore);
        }
        static int CellAt(Vector3 p)=>Mathf.Clamp(Mathf.RoundToInt(p.z/Cell),1,Depth-2)*Width+
            Mathf.Clamp(Mathf.RoundToInt(p.x/Cell)+40,1,Width-2);

        // Extend the reachable area by one closed door at a time. Record the
        // approach side from the route, even when the path goes around a corner.
        readonly Dictionary<int,(HospitalDoor door,float side)> crossings=new();
        void ExtendThroughDoors(HospitalTour tour,List<(HospitalDoor door,float side)> route,ref int tail){
            foreach(var door in tour.doors){
                if(!tour.CanMonsterOpen(door)||door.span<Radius*2)continue;
                bool queued=false;
                foreach(var entry in route)
                    if(entry.door==door){queued=true;break;}
                if(queued)continue;
                var frame=door.transform;
                var offset=frame.forward*(Radius+.32f);
                int a=CellAt(frame.position-offset),b=CellAt(frame.position+offset);
                float side=-1;
                if(from[a]<0){(a,b)=(b,a);side=1;}
                if(from[a]<0||from[b]!=-1)continue;
                var p=World(b);
                if(Physics.CheckCapsule(p+bottom,p+top,Radius,1,QueryTriggerInteraction.Ignore))continue;
                from[b]=a;
                crossings.Add(b,(door,side));
                queue[tail++]=b;
            }
        }

        // The player can stand closer to shelves than the monster's capsule allows.
        static bool WithinReach(Vector3 cell,Vector3 goal,float distanceSquared)=>
            distanceSquared<=1.2f*1.2f&&!Physics.Linecast(cell+Vector3.up,goal+Vector3.up,1,QueryTriggerInteraction.Ignore);

        public Vector3 Next(Vector3 start,Vector3 end,HospitalTour tour=null,List<(HospitalDoor door,float side)> route=null,
            bool closePursuit=false){
            start.y=end.y=0;
            if(!Blocked(start,end)){Reset();return end;}
            if(Time.time<refresh)return next;
            refresh=Time.time+.32f;
            // At a corner the player's centre can be unreachable even with a clear
            // approach to contact distance. Reuse the search buffers at 10 cm spacing.
            // Keep door planning on the full floor grid if the local approach fails.
            if(closePursuit&&(start-end).sqrMagnitude<3.5f*3.5f&&FindStep(start,end,null,null,true))
                return next;
            FindStep(start,end,tour,route,false);
            return next;
        }

        bool FindStep(Vector3 start,Vector3 end,HospitalTour tour,List<(HospitalDoor door,float side)> route,bool local){
            const int center=Depth/2*Width+Width/2;
            var origin = local ? new Vector3(Mathf.Floor(start.x*10)+.5f,0,Mathf.Floor(start.z*10)+.5f)*.1f : start;
            Vector3 Point(int i)=>local?origin+new Vector3(i%Width-Width/2,0,i/Width-Depth/2)*.1f:World(i);
            System.Array.Fill(from,-1);
            int seed=local?center:CellAt(start);
            queue[0]=from[seed]=seed;
            int best=seed,tail=1,head=0;
            float closest=(start-end).sqrMagnitude;
            crossings.Clear();
            while(true){
                if(head==tail){
                    if(local)return false;
                    if(route==null||!tour||WithinReach(World(best),end,closest))break;
                    ExtendThroughDoors(tour,route,ref tail);
                    if(head==tail)break;
                }
                int i=queue[head++];
                var cell=Point(i);
                float dist=(cell-end).sqrMagnitude;
                if(local&&dist<.52f*.52f&&WithinReach(cell,end,dist)){
                    best=i;
                    break;
                }
                if(crossings.Count>0){
                    // Only commit a route that actually reaches the target side.
                    // Otherwise retain the best reachable cell from the open area.
                    if(WithinReach(World(i),end,dist)){
                        for(int j=i;j!=seed;j=from[j])
                            if(crossings.TryGetValue(j,out var entry))route.Insert(0,entry);
                        Reset();
                        next=start;
                        return true;
                    }
                }else if(dist<closest){closest=dist;best=i;}
                if(!local&&crossings.Count==0&&dist<Cell*Cell*.55f)break;
                foreach(int dir in Directions){
                    int j=i+dir;
                    if(j<Width||j>=Count-Width||j%Width==0||j%Width==Width-1||from[j]!=-1)continue;
                    var p=Point(j);
                    if(local&&(p-start).sqrMagnitude>4*4){from[j]=-2;continue;}
                    if(permitted!=null&&!permitted(p)){from[j]=-2;continue;}
                    if(Physics.CheckCapsule(p+bottom,p+top,Radius,1,QueryTriggerInteraction.Ignore)){
                        from[j]=-2;continue;
                    }
                    from[j]=i;queue[tail++]=j;
                }
            }
            while(best!=seed&&from[best]!=seed&&Blocked(start,Point(best)))best=from[best];
            next=best==seed?start:Point(best);
            if(best!=seed)refresh=Time.time+Mathf.Min(.32f,Vector3.Distance(start,next)/2.58f);
            return true;
        }
    }
}
