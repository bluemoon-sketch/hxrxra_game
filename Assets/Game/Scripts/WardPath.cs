using UnityEngine;

namespace Ponyeo {
    // The lobby is flat. Sweep the controller first, and only search for a detour
    // when a bench, the counter or a door actually blocks the direct route.
    sealed class WardPath {
        const int Width=81,Depth=106,Count=Width*Depth;
        const float Cell=.4f;
        readonly float Radius;
        readonly Vector3 bottom,top;
        public WardPath(float radius,float height){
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
            var delta=end-start;
            return delta.sqrMagnitude>.001f&&Physics.CapsuleCast(start+bottom,start+top,
                Radius,delta.normalized,delta.magnitude,1,QueryTriggerInteraction.Ignore);
        }
        public Vector3 Next(Vector3 start,Vector3 end){
            start.y=end.y=0;
            if(!Blocked(start,end)){Reset();return end;}
            if(Time.time<refresh)return next;
            refresh=Time.time+.32f;
            System.Array.Fill(from,-1);
            int seed=Mathf.Clamp(Mathf.RoundToInt(start.z/Cell),1,Depth-2)*Width+
                Mathf.Clamp(Mathf.RoundToInt(start.x/Cell)+40,1,Width-2);
            queue[0]=from[seed]=seed;
            int best=seed,tail=1;
            float closest=(start-end).sqrMagnitude;
            for(int head=0;head<tail;head++){
                int i=queue[head];
                float dist=(World(i)-end).sqrMagnitude;
                if(dist<closest){closest=dist;best=i;}
                if(dist<Cell*Cell*.55f)break;
                foreach(int dir in Directions){
                    int j=i+dir;
                    if(j<Width||j>=Count-Width||j%Width==0||j%Width==Width-1||from[j]!=-1)continue;
                    var p=World(j);
                    if(Physics.CheckCapsule(p+bottom,p+top,Radius,1,QueryTriggerInteraction.Ignore)){
                        from[j]=-2;continue;
                    }
                    from[j]=i;queue[tail++]=j;
                }
            }
            while(best!=seed&&from[best]!=seed&&Blocked(start,World(best)))best=from[best];
            next=best==seed?start:World(best);
            if(best!=seed)refresh=Time.time+Mathf.Min(.32f,Vector3.Distance(start,next)/2.58f);
            return next;
        }
    }
}
