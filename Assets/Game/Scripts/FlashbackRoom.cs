using UnityEngine;

namespace Ponyeo {
    // All poses and pickup surfaces are expressed in metres relative to the room.
    public sealed class FlashbackRoom {
        const string path="Flashback/Room/";
        readonly Transform root,exit,cooler;
        readonly Light coldLight;
        public Vector3 Torch=>new(-1.28f,.774f,1.28f);
        public Vector3 Cheese=>new(1.488f,.458f,-.94f);
        public Vector3 FridgeHandle=>cooler.localPosition+cooler.localRotation*new Vector3(.064f,.608f,-.58f);
        public Vector3 DoorHandle=>exit.localPosition+exit.localRotation*new Vector3(.799f,1.044f,-.086f);

        public FlashbackRoom(Transform parent){
            root=parent;
            Shell();
            // One continuous Rodin workstation, including the microphone arm and monitors.
            var desk=Place("Broadcast",new Vector3(-.65f,0,1.54f));
            Solid(desk,new Vector3(-.04f,.395f,0),new Vector3(1.88f,.79f,.89f));
            Solid(desk,new Vector3(.04f,1.075f,.09f),new Vector3(1.85f,.57f,.6f));
            var seat=Place("Seat",new Vector3(-.64f,0,.75f),161);
            Solid(seat,new Vector3(0,.56f,.02f),new Vector3(.55f,1.12f,.53f));
            var bed=Place("Sleep",new Vector3(1.2f,0,1.02f));
            Solid(bed,new Vector3(-.13f,.255f,0),new Vector3(1.09f,.51f,1.92f));
            Solid(bed,new Vector3(0,.425f,.77f),new Vector3(1.5f,.85f,.39f));
            Place("Window",new Vector3(1.91f,.89f,.83f),90);
            Place("Rack",new Vector3(-1.962f,.87f,-.15f),-90);
            var fridge=Place("Chiller",new Vector3(1.63f,0,-.94f),90);
            Solid(fridge,new Vector3(0,.54f,0),new Vector3(.68f,1.08f,.72f));
            cooler=Place("CoolerLeaf",new Vector3(1.266f,0,-1.178f),90,"Chiller");
            Solid(cooler,new Vector3(.032f,.54f,-.261f),new Vector3(.064f,.9f,.53f));
            Place("Exit",new Vector3(.10f,0,-2.04f),180);
            exit=Place("ExitLeaf",new Vector3(.568f,0,-2.04f),180,"Exit");
            Solid(exit,new Vector3(.468f,1.05f,0),new Vector3(.934f,2.1f,.062f));

            var key=Lamp("Warm ceiling",new Vector3(-.23f,2.49f,-.18f),new Color(1,.84f,.77f),4.3f,5.6f);
            key.type=LightType.Spot;
            key.transform.localRotation=Quaternion.Euler(90,0,0);
            key.spotAngle=146;key.innerSpotAngle=108;
            key.shadows=LightShadows.Soft;
            key.shadowNormalBias=.18f;
            Lamp("Monitor glow",new Vector3(-.74f,1.21f,1.32f),new Color(.49f,.69f,1),.24f,1.95f);
            Lamp("Bedside light",new Vector3(1.67f,.91f,1.71f),new Color(1,.59f,.33f),.35f,1.87f);
            Lamp("Evening sky",new Vector3(1.58f,1.78f,.67f),new Color(.45f,.58f,1),.58f,2.85f);
            coldLight=Lamp("Cooler light",new Vector3(1.293f,.681f,-.94f),new Color(.71f,.9f,1),0,.89f);
            SetDoor(0);
            SetFridge(0);
        }

        public void SetFridge(float open01){
            float t=Mathf.Clamp01(open01);
            cooler.localRotation=Quaternion.Euler(0,Mathf.Lerp(177,77,t),0);
            coldLight.intensity=.079f*Mathf.SmoothStep(0,1,t*5);
        }

        public void SetDoor(float open01){
            // Push into the corridor. The left jamb remains stationary.
            exit.localRotation=Quaternion.Euler(0,Mathf.Lerp(180,80,open01),0);
        }

        Transform Place(string model,Vector3 position,float yaw=0,string finish=null){
            var pivot=new GameObject(model).transform;
            pivot.SetParent(root,false);
            pivot.localPosition=position;
            pivot.localRotation=Quaternion.Euler(0,yaw,0);
            var art=Object.Instantiate(Resources.Load<GameObject>(path+"Mesh/"+model),pivot,false);
            art.GetComponentInChildren<MeshRenderer>().sharedMaterial=Resources.Load<Material>(path+"Mat/"+(finish??model));
            return pivot;
        }
        static void Solid(Transform parent,Vector3 center,Vector3 size){
            var box=parent.gameObject.AddComponent<BoxCollider>();
            box.center=center;
            box.size=size;
        }
        Light Lamp(string name,Vector3 point,Color color,float intensity,float range){
            var light=new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root,false);
            light.transform.localPosition=point;
            light.type=LightType.Point;light.color=color;light.range=range;light.intensity=intensity;
            return light;
        }
        void Shell(){
            // Reuse the fluted and smooth faces of the same Rodin oak cladding.
            void Panel(Vector3 center,Vector3 size,float yaw=0,bool grooved=false){
                var panel=Place("Oak",center,yaw,grooved?"Oak":"Ivory");
                panel.localScale=size;
                Solid(panel,Vector3.zero,Vector3.one);
                if(!grooved&&size.y>.08f)panel.GetChild(0).Rotate(-90,0,0,Space.Self);
            }
            Panel(new Vector3(0,1.275f,2.04f),new Vector3(4.16f,2.56f,.08f),0,true);
            Panel(new Vector3(-2.04f,1.275f,0),new Vector3(4.06f,2.56f,.08f),-90);
            Panel(new Vector3(2.04f,1.275f,0),new Vector3(4.06f,2.56f,.08f),90);
            Panel(new Vector3(-1.239f,1.275f,-2.062f),new Vector3(1.682f,2.56f,.08f),180);
            Panel(new Vector3(1.339f,1.275f,-2.062f),new Vector3(1.482f,2.56f,.08f),180);
            Panel(new Vector3(.10f,2.35f,-2.063f),new Vector3(1.06f,.41f,.08f),180);
            Panel(new Vector3(0,2.59f,-.88f),new Vector3(4.16f,.08f,5.88f));
            Panel(new Vector3(-1.02f,1.275f,-2.96f),new Vector3(1.77f,2.56f,.08f),-90);
            Panel(new Vector3(1.22f,1.275f,-2.96f),new Vector3(1.77f,2.56f,.08f),90);
            Panel(new Vector3(.10f,1.275f,-3.84f),new Vector3(2.26f,2.56f,.08f),180);
            var floor=Place("Oak",new Vector3(0,-.045f,-.9f));
            floor.localRotation=Quaternion.Euler(90,0,0);
            floor.localScale=new Vector3(4.16f,5.94f,.09f);
            Solid(floor,Vector3.zero,Vector3.one);
        }
    }
}
