using UnityEngine;

namespace Ponyeo {
    // Keep references to the baked actors so rebaking their motion library preserves encounters.
    public sealed class UpperWardRoster : ScriptableObject {
        public GameObject surgeon,internist,spider,oxygen,cast,iv;

        internal System.Collections.IEnumerator Place(HospitalTour tour,System.Action<WardMonster[]> ready){
            var group=new GameObject("2F - Outpatient ward");
            group.SetActive(false);
            group.transform.SetParent(tour.floors[1].transform,false);
            // The outpatient floor has no baked shelters. Reuse the working hinged locker.
            var template=System.Array.Find(tour.lockers,t=>t&&t.name=="HideLocker"&&t.Find("Hinge"));
            void Shelter(float x,float z){
                var unit=Instantiate(template,group.transform,false);
                unit.localPosition=new Vector3(x,.002f,z);
                unit.localRotation=Quaternion.identity;
                var solid=unit.gameObject.AddComponent<BoxCollider>();
                solid.size=new Vector3(.912f,2.08f,.774f);
                solid.center=Vector3.up*1.038f;
                System.Array.Resize(ref tour.lockers,tour.lockers.Length+1);
                tour.lockers[^1]=unit;
            }
            Shelter(-13.8f,31.22f); // CT
            Shelter(.45f,9.42f);    // Blood collection
            Shelter(8.7f,41.38f);   // Neurology
            WardMonster Spawn(GameObject model,UpperKind kind,int hits,float radius,float height,
                              Vector2 start,params Vector2[] route){
                Vector3 World(Vector2 p)=>group.transform.TransformPoint(p.x,.015f,p.y);
                var actor=Instantiate(model,group.transform,false);
                actor.name=model.name;
                actor.layer=10;
                actor.transform.SetPositionAndRotation(World(start),route.Length==0?group.transform.rotation:Quaternion.LookRotation(World(route[0])-World(start)));
                var body=actor.AddComponent<CharacterController>();
                body.radius=radius;
                body.height=height;
                body.center=Vector3.up*(height*.5f);
                body.stepOffset=.12f;
                body.skinWidth=.022f;
                var monster=actor.AddComponent<WardMonster>();
                monster.tour=tour;
                monster.upperKind=kind;
                if(kind==UpperKind.Surgeon)monster.theatreBounds=tour.ClinicBoundsAt(start);
                monster.maxHP=hits;
                monster.patrol=System.Array.ConvertAll(route,World);
                return monster;
            }
            yield return null;
            var nest=SpiderNest.Create(tour,group.transform);
            var build=nest.Build();
            while(build.MoveNext())yield return null;
            yield return null;
            // The internist is a sight-driven threat, outside the combat roster.
            tour.PlaceWatcher(internist,group.transform);
            yield return null;
            var monsters=new[]{
                Spawn(surgeon,UpperKind.Surgeon,WardMonster.SurgeonHealth,.42f,2.22f,
                    new(10.5f,10.8f),new(10.5f,12.6f),new(8.9f,12.3f),new(10.5f,10.8f)),
                Spawn(spider,UpperKind.Spider,WardMonster.SpiderHealth,.46f,1.63f,nest.StartPoint,nest.Route),
                Spawn(oxygen,UpperKind.Oxygen,15,.32f,1.72f,
                    new(-6.3f,27.8f),new(-6.3f,23.32f),new(-6.3f,30.8f)),
                Spawn(cast,UpperKind.Cast,24,.34f,1.82f,
                    new(6.3f,21.2f),new(6.3f,23.3f),new(6.3f,18.6f)),
                // Face the abandoned transport. An empty route guards home between encounters.
                Spawn(iv,UpperKind.IV,12,.31f,1.86f,new(-5.79f,13.04f)),
                Spawn(Resources.Load<GameObject>("LandingPatients/ScopeHunter"),UpperKind.Scope,12,.29f,1.67f,new(2.96f,28.18f))
            };
            var hunter=System.Array.Find(monsters,m=>m.upperKind==UpperKind.Scope);
            hunter.transform.localScale=Vector3.one*.97f;
            hunter.transform.localRotation=Quaternion.Euler(0,180,0);
            hunter.gameObject.SetActive(false);
            var spiderActor=System.Array.Find(monsters,m=>m.upperKind==UpperKind.Spider);
            spiderActor.nest=nest;
            nest.ArmAmbush(spiderActor);
            group.SetActive(true);
            ready(monsters);
        }
    }
}
