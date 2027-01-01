using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace Ponyeo {
    // All poses and pickup surfaces are expressed in metres relative to the room.
    public sealed class FlashbackRoom {
        const string path="Flashback/Room/";
        readonly Transform root,exit,cooler;
        // In the 40 cm plan, the fridge faces into the room from A6.
        static readonly Vector3 CoolerCenter = new(-1.605f,0,-.20f);
        public static readonly Quaternion CoolerRotation = Quaternion.Euler(0,90,0);
        static readonly Vector3 CoolerHinge = CoolerCenter+CoolerRotation*new Vector3(-.27f,0,.357f);
        public Vector3 CoolerPoint(float x,float y,float z)=>CoolerCenter+CoolerRotation*new Vector3(x,y,z);
        public bool InFrontOfCooler(Vector3 point)=>Vector3.Dot(point-CoolerCenter,CoolerRotation*Vector3.forward)>.38f;
        public Transform Rack {get;}
        static readonly Vector3 DeskShift=Vector3.left*.4f;
        static readonly Vector3 BedShift=Vector3.right*.96f;
        public Vector3 MonitorPoint(float x)=>DeskShift+new Vector3(Mathf.Clamp(x-DeskShift.x,-1.22f,.12f),1.12f,1.4f);
        // The hinge sits 18 mm forward of the imported door origin.
        static readonly Vector3 CoolerHingeOffset = new Vector3(.018f,0,0);
        readonly Light coldLight;
        Animation mochiIdle;
        public SkinnedMeshRenderer MochiSkin {get;private set;}
        public MeshFilter Computer {get;}
        public Transform Wardrobe {get;}
        public MeshFilter WardrobeFront {get;}
        public MeshFilter FridgeDoor {get;}
        public MeshFilter ExitDoor {get;}
        public MeshFilter MirrorFrame {get;}
        public Transform Mirror {get;}
        public Matrix4x4 ComputerMask {get;}
        public Vector3 Mochi=>mochiIdle.transform.position+Vector3.up*.13f;
        public Vector3 Torch=>DeskShift+new Vector3(-.26f,.774f,1.218f);
        public Vector3 Cheese=>CoolerPoint(0,.458f,.142f);
        public Vector3 FridgeHandle=>cooler.localPosition+cooler.localRotation*new Vector3(.041f,.608f,-.59f);
        public Vector3 DoorHandle=>exit.localPosition+exit.localRotation*new Vector3(.799f,1.044f,-.086f);

        public FlashbackRoom(Transform parent,Camera view=null){
            root=parent;
            Shell();
            CatCorner();
            Place("Keycaps",DeskShift+new Vector3(-.788f,.775f,1.401f));
            Place("Mouse",DeskShift+new Vector3(-.433f,.775f,1.395f),-8);
            Place("StudioMic",DeskShift+new Vector3(-.276f,.736f,1.382f),-16);
            var lamp=Place("Opal",BedShift+new Vector3(1.647f,.408f,1.663f),30).GetComponentInChildren<MeshRenderer>();
            lamp.sharedMaterials=new[]{lamp.sharedMaterial,Resources.Load<Material>(path+"Mat/OpalGlass")};
            var desk=Place("Broadcast",DeskShift+new Vector3(-.65f,0,1.54f));
            Computer=desk.GetComponentInChildren<MeshFilter>();
            // The monitors, computer tower and desk are a single imported mesh.
            ComputerMask=desk.worldToLocalMatrix*Computer.transform.localToWorldMatrix;
            Solid(desk,new Vector3(-.04f,.395f,0),new Vector3(1.88f,.79f,.89f));
            Solid(desk,new Vector3(.04f,1.075f,.09f),new Vector3(1.85f,.57f,.6f));
            var seat=Place("Seat",DeskShift+new Vector3(-.64f,0,.75f),161);
            Solid(seat,new Vector3(0,.56f,.02f),new Vector3(.55f,1.12f,.53f));
            var bed=Place("Sleep",BedShift+new Vector3(1.2f,0,1.02f));
            Solid(bed,new Vector3(-.13f,.255f,0),new Vector3(1.09f,.51f,1.92f));
            Solid(bed,new Vector3(0,.425f,.77f),new Vector3(1.5f,.85f,.39f));
            var window=Place("Window",new Vector3(2.71f,.89f,.83f),90).GetComponentInChildren<MeshRenderer>();
            window.sharedMaterials=new[]{window.sharedMaterial,Resources.Load<Material>(path+"Mat/WindowHardware"),
                Resources.Load<Material>(path+"Mat/WallTrim"),Resources.Load<Material>(path+"Mat/BedroomNight"),
                Resources.Load<Material>(path+"Mat/BedroomLinen")};
            Rack=Place("Rack",new Vector3(.636f,.87f,1.962f));
            var bag=Place("HororaPack",new Vector3(-1.835f,0,.514f),-84);
            Solid(bag,new Vector3(0,.19f,0),new Vector3(.285f,.38f,.194f));
            Mirror=Place("DressingMirror",new Vector3(1.34f,.105f,-1.973f),180);
            var frame=Mirror.GetComponentInChildren<MeshRenderer>();
            MirrorFrame=frame.GetComponent<MeshFilter>();
            frame.sharedMaterials=new[]{frame.sharedMaterial,Resources.Load<Material>(path+"Mat/DressingGlass")};
            Mirror.gameObject.AddComponent<DressingMirror>().Bind(view,frame);
            Wardrobe=Place("Wardrobe",new Vector3(2.476f,0,-1.39f),90);
            WardrobeFront=Wardrobe.GetComponentInChildren<MeshFilter>();
            Solid(Wardrobe,new Vector3(0,.98f,0),new Vector3(1.14f,1.96f,.568f));
            var fridge=Place("Chiller",CoolerCenter,270);
            Solid(fridge,new Vector3(0,.54f,0),new Vector3(.68f,1.08f,.72f));
            cooler=Place("CoolerLeaf",CoolerHinge,0,"Chiller");
            FridgeDoor=cooler.GetComponentInChildren<MeshFilter>();
            Solid(cooler,new Vector3(.019f,.556f,-.272f),new Vector3(.079f,.93f,.544f));
            Place("Exit",new Vector3(.10f,0,-2.04f),180);
            exit=Place("ExitLeaf",new Vector3(.568f,0,-2.04f),180,"Exit");
            ExitDoor=exit.GetComponentInChildren<MeshFilter>();
            Solid(exit,new Vector3(.468f,1.05f,0),new Vector3(.934f,2.1f,.062f));

            var key=Lamp("Warm ceiling",new Vector3(.17f,2.49f,-.18f),new Color(1,.84f,.77f),4.3f,5.6f,1u);
            // Both ceiling lights share this fitting. The cover must not shadow either light.
            var fixture=Place("BedroomCeilingLight",new Vector3(key.transform.localPosition.x,2.553f,key.transform.localPosition.z))
                .GetComponentInChildren<MeshRenderer>();
            fixture.sharedMaterials=new[]{fixture.sharedMaterial,Resources.Load<Material>(path+"Mat/OpalCover"),
                Resources.Load<Material>(path+"Mat/ChampagneTrim")};
            fixture.shadowCastingMode=ShadowCastingMode.Off;
            // Only the ceiling receives the light scattered by the diffuser.
            Lamp("Ceiling bounce",key.transform.localPosition-Vector3.up*0.59f,
                new Color(1,.945f,.9f),0.39f,2.5f,CeilingMask);
            key.type=LightType.Spot;
            key.transform.localRotation=Quaternion.Euler(90,0,0);
            key.spotAngle=146;key.innerSpotAngle=108;
            key.shadows=LightShadows.Soft;
            key.shadowNormalBias=.18f;
            key.shadowBias=.06f;
            key.shadowStrength=.56f;
            // The two receivers share one light position. Only the floor sees the player shadow.
            var roomLight=key.GetUniversalAdditionalLightData();
            roomLight.customShadowLayers=true;
            roomLight.shadowRenderingLayers=1u;
            var ground=Lamp("Ceiling on floor",key.transform.localPosition,key.color,key.intensity,key.range);
            ground.type=LightType.Spot;
            ground.transform.localRotation=key.transform.localRotation;
            ground.spotAngle=key.spotAngle;
            ground.innerSpotAngle=key.innerSpotAngle;
            ground.shadows=LightShadows.Soft;
            ground.shadowBias=key.shadowBias;
            ground.shadowNormalBias=key.shadowNormalBias;
            ground.shadowStrength=key.shadowStrength;
            var groundLight=ground.GetUniversalAdditionalLightData();
            groundLight.renderingLayers=FloorMask;
            groundLight.customShadowLayers=true;
            groundLight.shadowRenderingLayers=1u|ActorMask;
            Lamp("Monitor glow",DeskShift+new Vector3(-.74f,1.21f,1.32f),new Color(.49f,.69f,1),.24f,1.95f);
            Lamp("Bedside light",BedShift+new Vector3(1.647f,.611f,1.663f),new Color(1,.59f,.33f),.086f,1.44f);
            Lamp("Evening sky",new Vector3(2.19f,1.83f,.81f),new Color(.48f,.62f,1),.54f,2.85f);
            coldLight=Lamp("Cooler light",CoolerPoint(0,.681f,.337f),new Color(.71f,.9f,1),0,.89f);
            SetDoor(0);
            SetFridge(0);
        }

        public void SetFridge(float open01){
            float t=Mathf.Clamp01(open01);
            cooler.localRotation=CoolerRotation*Quaternion.Euler(0,Mathf.Lerp(270,170,t),0);
            cooler.localPosition=CoolerHinge-cooler.localRotation*CoolerHingeOffset;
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
            art.GetComponentInChildren<Renderer>().sharedMaterial=Resources.Load<Material>(path+"Mat/"+(finish??model));
            return pivot;
        }
        static void Solid(Transform parent,Vector3 center,Vector3 size){
            var box=parent.gameObject.AddComponent<BoxCollider>();
            box.center=center;
            box.size=size;
        }
        Light Lamp(string name,Vector3 point,Color color,float intensity,float range,uint layers=1u|FloorMask){
            var light=new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root,false);
            light.transform.localPosition=point;
            light.type=LightType.Point;light.color=color;light.range=range;light.intensity=intensity;
            light.GetUniversalAdditionalLightData().renderingLayers=layers;
            return light;
        }
        const uint FloorMask=2u,ActorMask=4u,CeilingMask=8u;
        readonly List<(Renderer skin,ShadowCastingMode shadows,uint mask)> actors=new();

        public void LightCharacter(Transform visual){
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!System.Array.Exists(skin.sharedMaterials,m=>m&&(m.shader.name=="Horora/Character"||m.shader.name=="Horora/Head")))continue;
                actors.Add((skin,skin.shadowCastingMode,skin.renderingLayerMask));
                skin.renderingLayerMask=ActorMask;
                skin.shadowCastingMode=ShadowCastingMode.TwoSided;
            }
        }

        public void RestoreCharacter(){
            foreach(var actor in actors){
                if(!actor.skin)continue;
                actor.skin.shadowCastingMode=actor.shadows;
                actor.skin.renderingLayerMask=actor.mask;
            }
            actors.Clear();
        }

        void CatCorner(){
            var tower=Place("CatTree",new Vector3(-1.58f,0,-1.51f),90);
            Solid(tower,new Vector3(0,.55f,0),new Vector3(.64f,1.10f,.75f));
            var cat=Place("Mackerel",tower.localPosition+Vector3.up*1.095f,62);
            var skin=cat.GetComponentInChildren<SkinnedMeshRenderer>();
            MochiSkin=skin;
            var idle=skin.gameObject.AddComponent<Animation>();
            mochiIdle=idle;
            var loop=Resources.Load<AnimationClip>(path+"CatIdle");
            idle.AddClip(loop,"CatIdle");
            idle.AddClip(loop,"CatRest");
            idle.clip=loop;
            idle.wrapMode=WrapMode.Loop;
            idle.Play("CatIdle");

            Place("Kibble",new Vector3(-.98f,0,-1.79f));
            Place("WaterDish",new Vector3(-.71f,0,-1.79f));
            var tray=Place("Litter",new Vector3(2.535f,0,-.24f),-90);
            Solid(tray,new Vector3(0,.1f,0),new Vector3(.52f,.21f,.44f));
        }
        public void SettleMochi(){
            // Blend out of grooming or stretching into the quiet part of the idle loop.
            string next=mochiIdle.IsPlaying("CatIdle")?"CatRest":"CatIdle";
            mochiIdle.CrossFade(next,.32f);
            mochiIdle[next].time=24.5f;
        }
        // The gameplay camera uses the default renderer outside the flat.
        // Quality tiers without the bedroom renderer keep their own defaults.
        internal static void SetBedroomRenderer(Camera camera,bool active){
            var pipeline=UniversalRenderPipeline.asset;
            if(!pipeline)return;
            var renderers=pipeline.rendererDataList;
            for(int i=0;i<renderers.Length;i++){
                if(!renderers[i]||renderers[i].name!="Bedroom_Renderer")continue;
                camera.GetUniversalAdditionalCameraData().SetRenderer(active?i:-1);
                return;
            }
        }

        void Shell(){
            // Keep the boards on the floor. The walls use the smooth face with planar UVs.
            void Panel(Vector3 center,Vector3 size,float yaw=0,bool ceiling=false,bool hall=false,bool doorway=false){
                var panel=ceiling?Place("Oak",center,yaw,"Ivory"):
                    doorway?Place("DoorwayWall",center,yaw,"PaperedWall"):
                    Place("PaperedWall",center,yaw,hall?"LandingWall":null);
                panel.localScale=size;
                if(!doorway)Solid(panel,Vector3.zero,Vector3.one);
                if(ceiling){
                    panel.GetComponentInChildren<MeshRenderer>().renderingLayerMask|=CeilingMask;
                    return;
                }
                panel.GetChild(0).Rotate(-90,0,0,Space.Self);
                var paper=new MaterialPropertyBlock();
                // Align the wallpaper to the room origin.
                const float repeat=1.74f;
                float left=Vector3.Dot(center,panel.localRotation*Vector3.right)-size.x*.5f;
                paper.SetVector("_BaseMap_ST",hall?new Vector4(size.x/2.56f,.996f,0,.002f):
                    new Vector4(size.x/repeat,size.y/repeat,left/repeat,(center.y-size.y*.5f-.055f)/repeat));
                panel.GetComponentInChildren<MeshRenderer>().SetPropertyBlock(paper);
            }
            // Extend only the window side. The landing, doorway, and desk stay registered.
            const float extension=.8f;
            Panel(new Vector3(extension/2,1.275f,2.04f),new Vector3(4.25f+extension,2.56f,.08f));
            Panel(new Vector3(-2.04f,1.275f,0),new Vector3(4.17f,2.56f,.08f),-90);
            Panel(new Vector3(2.04f+extension,1.275f,0),new Vector3(4.17f,2.56f,.08f),90);
            // One continuous wallpaper surface, with the original opening and collision bounds.
            Panel(new Vector3(extension/2,1.275f,-2.062f),new Vector3(4.16f+extension,2.56f,.08f),180,doorway:true);
            Solid(root,new Vector3(-1.239f,1.275f,-2.062f),new Vector3(1.682f,2.56f,.08f));
            Solid(root,new Vector3(1.339f+extension/2,1.275f,-2.062f),new Vector3(1.482f+extension,2.56f,.08f));
            Solid(root,new Vector3(.10f,2.35f,-2.063f),new Vector3(1.06f,.41f,.08f));
            Panel(new Vector3(extension/2,2.59f,-.88f),new Vector3(4.16f+extension,.08f,5.88f),ceiling:true);
            Panel(new Vector3(-1.02f,1.275f,-2.96f),new Vector3(1.77f,2.56f,.08f),-90,hall:true);
            Panel(new Vector3(1.22f,1.275f,-2.96f),new Vector3(1.77f,2.56f,.08f),90,hall:true);
            Panel(new Vector3(.10f,1.275f,-3.84f),new Vector3(2.26f,2.56f,.08f),180,hall:true);
            Place("WallTrim",Vector3.zero);
            // Start the stone finish at the threshold. Keep one continuous floor collider.
            var tiles=Place("PaperedWall",new Vector3(.1f,-.041f,-2.945f),0,"LandingFloor");
            tiles.localScale=new Vector3(2.26f,.09f,1.81f);
            tiles.GetComponentInChildren<MeshRenderer>().renderingLayerMask=FloorMask;
            Lamp("Hall ceiling",new Vector3(.1f,2.32f,-3.15f),new Color(.78f,.88f,1f),.72f,1.95f);
            // Use the slab with planar UVs so the boards keep their width across the room.
            var floor=Place("PaperedWall",new Vector3(extension/2,-.045f,-.9f),0,"Oak");
            floor.GetChild(0).Rotate(-90,0,0,Space.Self);
            floor.GetComponentInChildren<MeshRenderer>().renderingLayerMask=FloorMask;
            floor.localRotation=Quaternion.Euler(90,0,0);
            floor.localScale=new Vector3(4.16f+extension,5.94f,.09f);
            var boards=new MaterialPropertyBlock();
            var ground=floor.GetComponentInChildren<MeshRenderer>();
            var tile=ground.sharedMaterial.GetTextureScale("_BaseMap");
            var offset=ground.sharedMaterial.GetTextureOffset("_BaseMap");
            boards.SetVector("_BaseMap_ST",new Vector4(tile.x*floor.localScale.x/4.16f,tile.y,offset.x,offset.y));
            ground.SetPropertyBlock(boards);
            Solid(floor,Vector3.zero,Vector3.one);
        }
    }
}
