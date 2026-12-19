using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    internal sealed partial class SpiderNest {
        readonly HospitalDoor[] exits=new HospitalDoor[2];
        readonly SilkLayer[] curtains=new SilkLayer[2];
        readonly BoxCollider[] barriers=new BoxCollider[2];
        readonly bool[] closing=new bool[2];
        readonly int[] built={-1,-1};
        WardMonster guardian;
        bool defeated;
        internal bool Introducing {get;private set;}
        internal Vector3 Center=>Point(.5f,.5f);
        internal Vector3 AboveHole=>Center+Vector3.up*4.54f;
        internal Vector3 Flight(Vector3 ground,float height){
            // Move laterally while the torso is still below the ceiling.
            var p=Vector3.Lerp(ground,Center,SmoothStep(0,1,height/.39f));
            p.y=Lerp(ground.y,AboveHole.y,height);
            return p;
        }
        void BindDoors(Vector3[] entries){
            for(int i=0;i<exits.Length;i++){
                var d=exits[i]=System.Array.Find(tour.doors,x=>x&&x.transform.IsChildOf(tour.floors[1].transform)
                    &&(x.transform.position-entries[i]).sqrMagnitude<.01f);
                var block=barriers[i]=new GameObject("Silk seal "+i).AddComponent<BoxCollider>();
                block.transform.SetParent(d.transform,false);
                block.center=Vector3.up*1.3f;
                block.size=new Vector3(d.span+.06f,2.66f,.23f);
                block.enabled=false;
            }
        }
        internal void ArmAmbush(WardMonster boss){
            guardian=boss;
            boss.gameObject.SetActive(false);
        }
        internal bool Inside(Vector3 pos){
            var p=new Vector2(pos.x,pos.z);
            return area.Contains(p)&&(p-area.center).sqrMagnitude<=16;
        }
        void Update(){
            if(!guardian||Introducing||defeated||guardian.gameObject.activeSelf||tour.level!=1||
               !tour.Entered||tour.BlockInput||tour.Hidden||tour.player.Busy||tour.player.hp<=0)return;
            if(!Inside(tour.player.transform.position))return;
            foreach(var d in exits)if(d.OpeningByMonster)return;
            Introducing=true;
            guardian.gameObject.SetActive(true);
            tour.StartCoroutine(tour.SpiderEntrance(guardian));
        }
        internal Vector3 Target(int i)=>exits[i].transform.position+Vector3.up*1.39f+Vector3.right*.19f;
        internal void Cast(int i,Vector3 from,float age){
            var door=exits[i];
            if(!door.SilkSealed){
                closing[i]=door.Open||door.OpeningByMonster;
                door.SilkSealed=barriers[i].enabled=true;
                sound.transform.position=from;
                sound.pitch=i==0?.91f:1.06f;
                sound.PlayOneShot(spit,.65f);
            }
            float travel=Clamp01(age/.29f);
            var end=Vector3.Lerp(from,Target(i),travel);
            active.Begin();
            if(age<.51f)for(int j=0;j<7;j++){
                var offset=Quaternion.AngleAxis(j*51,Vector3.right)*Vector3.up;
                active.Thread(from,end+offset*(.19f*travel),j*.018f,.006f,Pearl(.78f*(1-InverseLerp(.29f,.51f,age))),12);
            }
            active.Submit();
            if(travel<1)return;
            float spread=Clamp01((age-.29f)/.45f);
            if(closing[i]){
                door.Swing(1-spread,door.Side);
                if(spread>=1)closing[i]=false;
            }
            int step=RoundToInt(18*spread);
            if(built[i]==step)return;
            built[i]=step;
            var web=curtains[i]??=new SilkLayer(transform,silk,"Woven seal "+i,2);
            web.Begin();
            var rng=new System.Random(883+i);
            float Unit()=>(float)rng.NextDouble();
            var aim=Target(i);
            Vector3 Rim(int k){
                float u=Unit()*2-1;
                var p=(k%4) switch {
                    0=>new Vector3(0,u*1.16f,-door.span*.52f),
                    1=>new Vector3(0,1.16f,u*door.span*.51f),
                    2=>new Vector3(0,u*1.16f,door.span*.52f),
                    _=>new Vector3(0,-1.34f,u*door.span*.51f)
                };
                return aim+p+Vector3.right*(.09f*Unit());
            }
            for(int j=0;j<step*6;j++){
                var a=Rim(j);
                var b=Rim(j+2);
                var c=aim+new Vector3(Unit()*.12f,(Unit()-.5f)*1.28f,(Unit()-.5f)*.97f);
                web.Thread(a,c,.12f*Unit(),.003f+Unit()*.004f,Pearl(.66f));
                web.Thread(c,b,.09f*Unit(),.004f,Pearl(.6f));
                web.Thread(a,b,.22f*Unit(),.0028f,Pearl(.49f));
            }
            web.Submit();
        }
        internal void EndEntrance(bool complete){
            Introducing=false;
            if(!complete){
                ReleaseDoors();
                if(guardian)guardian.gameObject.SetActive(false);
            }
        }
        void ReleaseDoors(){
            for(int i=0;i<exits.Length;i++){
                if(exits[i]&&exits[i].SilkSealed){
                    exits[i].SilkSealed=false;
                    exits[i].Swing(0,exits[i].Side);
                }
                if(barriers[i])barriers[i].enabled=false;
                built[i]=-1;
                curtains[i]?.Hide();
            }
        }
        void OnDisable(){ReleaseDoors();}
        internal void Dissolve(){
            if(defeated)return;
            defeated=true;
            StartCoroutine(Burn());
        }
        IEnumerator Burn(){
            var clip=Resources.Load<AudioClip>("WardAudio/SpiderAsh");
            tour.cues.PlayOneShot(clip,.72f);
            // Take samples from the actual wall, door and impact strands.
            var motes=new System.Collections.Generic.List<Vector3>();
            foreach(var layer in GetComponentsInChildren<MeshFilter>()){
                if(!layer.TryGetComponent<MeshRenderer>(out var r)||!r.enabled||r.sharedMaterial!=silk)continue;
                var vertices=layer.sharedMesh.vertices;
                for(int i=0;i<vertices.Length;i+=76)motes.Add(vertices[i]);
            }
            var ash=new SilkLayer(transform,silk,"Spent silk");
            try{
                for(float t=0;t<2.1f;t+=Time.deltaTime){
                    silk.SetFloat("_Burn",Clamp01(t/1.43f));
                    ash.Begin();
                    for(int i=0;i<motes.Count;i++){
                        float age=t-.98f*Repeat(i*.618f,1);
                        if(age<=0||age>=1.08f)continue;
                        var p=motes[i];
                        var wind=new Vector3(.25f+.24f*Cos(i+age*4),.5f-.46f*age+.23f*Sin(4*i),.29f*Sin(i+age*3));
                        p+=wind*age;
                        float f=Sin(PI*age/1.08f);
                        ash.Line(p,p+new Vector3(.012f*Cos(i+age*9),.014f,.009f*Sin(i)),.005f*f,
                            new Color(.21f,.18f,.13f,.7f*f));
                    }
                    ash.Submit();
                    if(t>=1.35f&&exits[0].SilkSealed)ReleaseDoors();
                    yield return null;
                }
            }finally{
                ash.Dispose();
                ReleaseDoors();
            }
            gameObject.SetActive(false);
        }
    }
}
