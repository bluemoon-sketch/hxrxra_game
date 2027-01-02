using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        internal Rect Orthopedics(out Vector3[] entrances){
            clinics??=JsonUtility.FromJson<ClinicPlan>(outpatientPlan.text);
            var room=System.Array.Find(clinics.rooms,r=>r.name=="정형외과");
            var edges=System.Array.FindAll(clinics.doors,d=>
                ((Abs(d.x-room.left)<.1f||Abs(d.x-room.right)<.1f)&&d.z>=room.bottom&&d.z<=room.top)||
                ((Abs(d.z-room.bottom)<.1f||Abs(d.z-room.top)<.1f)&&d.x>=room.left&&d.x<=room.right));
            entrances=System.Array.ConvertAll(edges,d=>new Vector3(d.x,0,d.z));
            return Rect.MinMaxRect(room.left,room.bottom,room.right,room.top);
        }
    }
    internal sealed partial class SpiderNest : MonoBehaviour {
        HospitalTour tour;
        Rect area;
        GameObject model;
        internal Vector2 StartPoint{get;private set;}
        internal Vector2[] Route{get;private set;}
        readonly Transform[] eggs=new Transform[6];
        readonly Vector3[] rest=new Vector3[6];
        readonly Light[] glow=new Light[6];
        GameObject eggModel;
        internal sealed class Hatchling {
            internal Transform root;
            internal Transform[] bones;
            internal float stride;
            Vector3 restPosition;
            bool biting;
            float heading,turn;
            int turnFrame;
            internal void Crawl(float dt,float hop){
                if(dt>0){
                    float yaw=root.eulerAngles.y;
                    float rate=Clamp(DeltaAngle(heading,yaw)/(dt*420),-1,1);
                    turn=turnFrame==Time.frameCount-1?Lerp(turn,rate,1-Exp(-dt*17)):0;
                    turnFrame=Time.frameCount;
                    heading=yaw;
                }
                float steer=dt>0?turn*(1-Clamp01(hop)):0;
                stride+=dt*(rest>.52f?8:26);
                if(biting){
                    bones[0].localPosition=restPosition;
                    biting=false;
                }
                bones[0].localRotation=Quaternion.Euler(-26*hop,9*steer,Sin(stride)*4-7*steer);
                for(int i=0;i<8;i++){
                    float sign=i<4?1:-1;
                    float phase=stride+PI*((i%2)^(i/4))+.23f*(i%4);
                    float step=Max(0,Sin(phase));
                    bones[i+1].localRotation=Quaternion.Euler(0,sign*Cos(phase)*(13-7*sign*steer),sign*(step*(15-4*sign*steer)+hop*12));
                    bones[i+9].localRotation=Quaternion.Euler(0,0,sign*(step*9-hop*16));
                }
            }
            internal void Bite(float phase){
                // Freeze the stride so the same feet resume walking after the recoil.
                Crawl(0,0);
                float Ease(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,phase));
                float snap=Ease(.39f,.56f);
                float rise=Ease(0,.31f)-snap;
                float release=Ease(.61f,.81f);
                float bite=snap-release;
                float recoil=release-Ease(.81f,1);
                float pose=rise+bite+recoil;
                if(pose<=0)return;

                // Pitch around the leg sockets. Only the skin lunges, leaving the capsule in place.
                var pivot=Vector3.up*bones[1].localPosition.y;
                var pitch=Quaternion.Euler(-33*rise+10*bite-12*recoil,0,0);
                float lift=.085f*rise+.018f*bite+.046f*recoil+.26f*snap*(1-snap);
                float reach=-.064f*rise+.19f*bite-.024f*recoil;
                restPosition=bones[0].localPosition;
                biting=true;
                bones[0].localPosition=restPosition+pivot-pitch*pivot+new Vector3(0,lift,reach);
                bones[0].localRotation=pitch*Quaternion.Slerp(bones[0].localRotation,Quaternion.identity,pose);
                var counterPitch=Quaternion.Inverse(pitch);
                for(int i=0;i<8;i++){
                    var leg=bones[i+1];
                    var knee=bones[i+9];
                    var hinge=Vector3.Cross(knee.localPosition,Vector3.up).normalized;
                    int pair=i%4;
                    float side=i<4?1:-1;
                    // Fan the forelegs up, then rake inward. The rear pairs brace and push off.
                    float raise=pair==0?36:pair==1?14:pair==2?-9:-6;
                    float swing=pair<2?(18*rise-(pair==0?8:19)*bite+7*recoil):(-8*rise+16*bite);
                    float angle=raise*rise+(pair<2?3:-4)*bite+(pair<2?9:-4)*recoil;
                    float fold=pair<2?(-21*rise-5*bite-9*recoil):0;
                    leg.localRotation=counterPitch*Quaternion.Euler(0,side*swing,0)
                        *Quaternion.AngleAxis(angle,hinge)*Quaternion.Slerp(leg.localRotation,Quaternion.identity,pose);
                    knee.localRotation=Quaternion.AngleAxis(fold,hinge)*Quaternion.Slerp(knee.localRotation,Quaternion.identity,pose);
                }
            }
            internal readonly WardPath path=new WardPath(.095f,.32f);
            internal float rest;
        }
        const int BroodSize=6;
        readonly Hatchling[] brood=new Hatchling[BroodSize];
        // One guard per egg on each of the two waves. Survivors stay in the fight.
        internal readonly FluoroSpider[] guards=new FluoroSpider[BroodSize*2];
        internal void ClearGuards(){
            for(int i=0;i<guards.Length;i++){
                if(guards[i]){
                    guards[i].gameObject.SetActive(false);
                    Destroy(guards[i].gameObject);
                }
                guards[i]=null;
            }
        }
        void HatchGuards(int wave){
            int first=wave*BroodSize;
            for(int i=0;i<BroodSize;i++){
                int slot=first+i;
                var start=eggs[i].position;
                var at=GuardPosition(start);
                var go=Instantiate(model,at,Quaternion.LookRotation((Center-start).normalized),transform);
                var guard=guards[slot]=go.AddComponent<FluoroSpider>();
                guard.Bind(tour,i,(i+wave)%2==1);
                guard.Land(guards);
                Burst(at+Vector3.up*.32f,1.28f);
            }
        }
        Vector3 GuardPosition(Vector3 egg){
            var inward=Vector3.MoveTowards(egg,Center,.89f)-egg;
            for(int i=0;i<16;i++){
                int turn=(i%2==0?1:-1)*((i+1)/2);
                var point=egg+Quaternion.Euler(0,turn*22.5f,0)*inward;
                if(point.x<area.xMin+.4f||point.x>area.xMax-.4f||point.z<area.yMin+.4f||point.z>area.yMax-.4f||
                    (point-tour.player.transform.position).sqrMagnitude<1.35f||!Free(point,.35f))continue;
                bool crowded=false;
                foreach(var other in guards){
                    if(!other||other.Dead||(other.transform.position-point).sqrMagnitude>.81f)continue;
                    crowded=true;
                    break;
                }
                if(!crowded)return point;
            }
            return SafeLanding(egg,tour.player.transform.position);
        }
        internal static SpiderNest Create(HospitalTour tour,Transform parent){
            var go=new GameObject("Orthopedics - brood");
            go.transform.SetParent(parent,false);
            var nest=go.AddComponent<SpiderNest>();
            nest.tour=tour;
            nest.model=Resources.Load<GameObject>("Spiderling");
            nest.eggModel=Resources.Load<GameObject>("SpiderEggs");
            return nest;
        }
        Vector3 Corner(int i)=>new((i&1)==0?area.xMin:area.xMax,0,i<2?area.yMin:area.yMax);
        Vector3 Point(float u,float v)=>new(Lerp(area.xMin,area.xMax,u),.018f,Lerp(area.yMin,area.yMax,v));
        bool Free(Vector3 p,float r)=>!Physics.CheckCapsule(p+Vector3.up*(r+.05f),p+Vector3.up*(1.65f-r),r,1,QueryTriggerInteraction.Ignore);
        internal Vector3 SafeLanding(Vector3 origin,Vector3 avoid){
            for(int i=0;i<48;i++){
                float a=i*2.4f;
                var p=origin+new Vector3(Cos(a),0,Sin(a))*(i==0?0:1.57f+i*.055f);
                if((avoid-p).sqrMagnitude>1.35f&&Free(p,.49f)&&!Physics.Linecast(origin+Vector3.up,p+Vector3.up,1,QueryTriggerInteraction.Ignore))return p;
            }
            return origin;
        }
        internal System.Collections.IEnumerator Build(){
            area=tour.Orthopedics(out var entries);
            var center=Point(.5f,.5f);
            var dir=Vector3.zero;
            foreach(var door in entries)dir+=door-center;
            dir.y=0;
            dir=dir.sqrMagnitude>.01f?dir.normalized:Vector3.left;
            Vector2 RouteAt(Vector3 p)=>new(p.x,p.z);
            var span=Min(area.width,area.height);
            var side=Vector3.Cross(Vector3.up,dir);
            StartPoint=RouteAt(center-dir*(span*.16f));
            Route=new[]{RouteAt(center+dir*(span*.2f)),RouteAt(center+side*(area.height*.24f)),StartPoint,RouteAt(center-side*(area.height*.24f))};
            BindDoors(entries);
            var silkWork=Decorate(entries);
            while(silkWork.MoveNext())yield return null;
            yield return null;
            spray=new SilkLayer(transform,silk,"Broken threads");
            PrepareNestSounds();
            // Only the silk and encounter actors disappear on defeat or checkpoint load.
            var sacs=new GameObject("Orthopedics - egg sacs").transform;
            sacs.SetParent(transform.parent,false);
            for(int i=0;i<eggs.Length;i++){
                var spot=i<4?Corner(i)+(center-Corner(i)).normalized*1.25f:Point(.876f,i==4?.33f:.71f);
                spot.y=.015f;
                foreach(var entry in entries)if((spot-entry).sqrMagnitude<2.56f)spot=Vector3.Lerp(spot,center,.4f);
                var egg=eggs[i]=new GameObject("Egg sac "+i).transform;
                egg.SetParent(sacs,false);egg.position=spot;
                egg.rotation=Quaternion.Euler(0,Range(0,360),0);
                Instantiate(eggModel,egg,false);
                rest[i]=egg.localScale=Vector3.one*Range(.79f,1.19f);
                AnchorEgg(spot,rest[i].x);
                var lamp=glow[i]=new GameObject("Hatching").AddComponent<Light>();
                lamp.transform.SetParent(egg,false);
                lamp.transform.localPosition=new Vector3(0,.55f,0);
                lamp.range=1.74f;lamp.color=new Color(.85f,.69f,.31f);
                lamp.enabled=false;
            }
            yield return null;
            FinishSilk();
        }
        internal void PulseEggs(float phase){
            for(int i=0;i<eggs.Length;i++){
                float beat=phase*phase*(.53f+.47f*Sin(phase*36+i));
                glow[i].enabled=true;glow[i].intensity=1.4f*beat;
                eggs[i].localScale=rest[i]*(1+.13f*beat);
            }
        }
        Hatchling CreateYoung(int index){
            var go=Instantiate(model,transform,false);
            go.name="Spiderling "+index;
            return new Hatchling{root=go.transform,bones=go.GetComponent<SkinnedMeshRenderer>().bones,stride=index*1.93f};
        }
        internal void Hatch(int wave){
            HatchGuards(wave);
            for(int i=0;i<brood.Length;i++){
                var young=brood[i]??=CreateYoung(i);
                young.root.gameObject.SetActive(true);
                young.root.position=eggs[i].position;
                Emerge(i,young.root);
                young.root.localScale=Vector3.one*.04f;
                young.path.Reset();
                young.rest=0;
                glow[i].enabled=false;
                eggs[i].localScale=Vector3.Scale(rest[i],new Vector3(1,.47f,1));
                Burst(young.root.position+Vector3.up*.21f,.97f);
            }
            EggSound(true);
        }
        internal void Swarm(float dt,float age){
            var player=tour.player;
            bool target=!tour.Hidden&&!tour.BlockMonsters&&player.hp>0;
            for(int i=0;i<brood.Length;i++){
                var baby=brood[i];
                var t=baby.root;
                float grow=SmoothStep(0,1,age/.26f);
                t.localScale=Vector3.one*((.53f+.043f*(i%3))*grow*SmoothStep(0,1,(5-age)/.17f));
                var ground=t.position;ground.y=.016f;
                Vector3 goal=target?player.transform.position:eggs[i].position;
                goal.y=ground.y;
                var diff=goal-ground;
                float d=diff.magnitude;
                baby.rest-=dt;
                if(target&&d<.52f&&baby.rest<=0&&!Physics.Linecast(ground+Vector3.up*.25f,goal+Vector3.up*.25f,1,QueryTriggerInteraction.Ignore)){
                    player.WardDamage(Nip(age),1,.24f);
                    baby.rest=.89f;
                    Burst(ground+Vector3.up*.31f,.27f,true);
                }
                Vector3 next=baby.path.Next(ground,goal);next.y=ground.y;
                if(d>.31f&&baby.rest<.72f){
                    var direction=(next-ground).normalized;
                    if(direction.sqrMagnitude>.01f){
                        var step=Min((next-ground).magnitude,(4.45f+.26f*(i%3))*dt);
                        if(!Physics.SphereCast(ground+Vector3.up*.19f,.087f,direction,out _,step,1,QueryTriggerInteraction.Ignore))
                            ground+=direction*step;
                        t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(direction),900*dt);
                    }
                }
                if((ground-t.position).sqrMagnitude>.000001f&&d>.31f&&baby.rest<.72f)Scuttle(i,age);
                float hop=Sin(PI*Clamp01((.89f-baby.rest)/.29f));
                baby.Crawl(dt,hop);
                t.position=ground+Vector3.up*(.26f*(1-grow)+.3f*hop);
            }
        }
        internal void Despawn(){
            for(int i=0;i<brood.Length;i++){
                if(brood[i]!=null&&brood[i].root.gameObject.activeSelf){
                    Burst(brood[i].root.position+Vector3.up*.12f,.51f);
                    brood[i].root.gameObject.SetActive(false);
                }
                glow[i].enabled=false;eggs[i].localScale=rest[i];
            }
        }
        internal void ClearFight(){
            if(sound)sound.Stop();
            StopShots();
            ClearSpiderStrikes();
            binding.Begin();binding.Submit();
            Despawn();
        }
        void OnDestroy(){
            slash?.Dispose();room?.Dispose();active?.Dispose();spray?.Dispose();binding?.Dispose();
            foreach(var seal in curtains)seal?.Dispose();
            foreach(var stain in splats)stain?.Dispose();
            if(silk)Destroy(silk);
        }
    }
}
