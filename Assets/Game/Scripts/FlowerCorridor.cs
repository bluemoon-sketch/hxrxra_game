using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        GameObject BuildFlowerCorridor(){
            var hall=new GameObject("Flower corridor").transform;
            hall.position=new Vector3(100,0,0);
            const float half=2.4f, back=-1.15f, end=20, height=3.66f;
            const float length=end-back, middle=(end+back)*.5f;

            Transform Place(Transform source,Vector3 at,float yaw=0){
                var item=Instantiate(source,hall,false);
                item.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
                return item;
            }

            // Keep the original tile size and UVs. Only the enclosed strip is playable.
            var ward=floors[0].transform.Find("Ward1");
            foreach(string part in new[]{"Ward1_WardStone","Ward1_Ivory"}){
                var slab=Instantiate(ward.Find(part),hall,false);
                slab.localPosition+=Vector3.back*10;
                // The ceiling mesh includes door lintels. Keep them beyond the side walls.
                if(part=="Ward1_Ivory")slab.localScale=Vector3.Scale(slab.localScale,new Vector3(1.8f,1,1));
            }

            // The seal is a complete 5 m section of hospital wall, with its protective rails.
            // The FBX origin is the stair landing, so rotate about the panel centre instead.
            var panel=stairwell.Find("Seal 1/StairSeal(Clone)");
            var finish=new MaterialPropertyBlock();
            finish.SetColor("_BaseColor",new Color(.54f,.59f,.57f));
            var collision=new GameObject("Collision").transform;
            collision.SetParent(hall,false);
            void Block(Vector3 center,Vector3 size){
                var box=collision.gameObject.AddComponent<BoxCollider>();
                box.center=center;
                box.size=size;
            }
            void Wall(float x,float z,float yaw,float width){
                var wall=Place(panel,new Vector3(x,0,z),yaw);
                wall.localScale=new Vector3(width/5,1,1);
                wall.localPosition-=wall.localRotation*new Vector3(width/5,0,42);

                // Keep the stairwell paint continuous. All story marks are separate.
                var paint=wall.Find("StairSeal_Chalk").GetComponent<MeshRenderer>();
                float across=x==0?-1.12f:1.24f;
                float centre=x==0?.5f:(z-back)/width*across+(x<0?.05f:1.12f);
                finish.SetVector("_BaseMap_ST",new Vector4(.6f*across,.904f,centre+.2f*across,.14f));
                paint.SetPropertyBlock(finish);
            }
            // Extra space behind the starting line keeps the shoulder camera off the wall.
            Block(new Vector3(0,-.1f,middle),new Vector3(2*half,.2f,length));
            Block(new Vector3(0,height+.1f,middle),new Vector3(2*half,.2f,length));
            foreach(int side in new[]{-1,1}){
                float x=side*(half+.09f);
                float z=side<0?back-.09f:end+.09f;
                Wall(0,z,0,2*half);
                Block(new Vector3(0,height/2,z),new Vector3(2*half,height,.18f));
                for(int i=0;i<4;i++)Wall(x,back+(i+.5f)*length/4,90,length/4);
                Block(new Vector3(x,height/2,middle),new Vector3(.18f,height,length));
            }

            // Reuse the framed ward noticeboards without their interactive papers.
            var frame=Resources.Load<GameObject>("HallWaiting").transform.Find("Pediatrics and internal medicine/WardNotices");
            void Picture(int side,float z,Transform art,float tip=0){
                bool drawing=!art;
                float width=drawing?1.08f:.74f, h=drawing?.72f:1.11f;
                var pivot=new GameObject("Framed print").transform;
                pivot.SetParent(hall,false);
                pivot.SetLocalPositionAndRotation(new Vector3(side*(half-.048f),1.97f,z),Quaternion.Euler(0,-side*90,tip));
                var border=Instantiate(frame,pivot,false);
                border.SetLocalPositionAndRotation(Vector3.down*(h+.108f)*.5f,Quaternion.identity);
                border.localScale=new Vector3((width+.108f)/1.236f,(h+.108f)/.751f,1);
                var print=drawing?PlaceSheet(pivot,"Checkup",ChildDrawing,0):Instantiate(art,pivot,false);
                print.SetLocalPositionAndRotation(Vector3.forward*.044f,Quaternion.Euler(0,180,0));
                print.localScale=new Vector3(width/.084f,h/.126f,.17f);
            }
            var heart=internalMedicine.transform.Find("Cardiac exam/HeartChart");
            var lung=internalMedicine.transform.Find("Examination supplies/LungChart");
            var brain=neurology.transform.Find("Neurologist/BrainChart");
            var stomach=endoscopy.transform.Find("Scope Room I - Video endoscopy/DigestiveChart");
            Picture(-1,3.6f,lung);
            Picture(1,6.4f,heart);
            Picture(-1,10.4f,brain,-3);
            Picture(1,13.8f,stomach,4);
            Picture(-1,17.5f,null,5);
            FlowerWallMarks(hall,half,end);

            // Three low obstacles cross the centre line, leaving alternate sides clear.
            var theatre=operatingTheatre.transform.Find("Operating field");
            Place(theatre.Find("MayoCart"),new Vector3(-1.84f,0,3.42f),12);
            Place(theatre.Find("IVStand"),new Vector3(-2,0,4.37f),57);
            Place(endoscopy.transform.Find("Recovery - East/RecoveryBed"),new Vector3(.76f,0,5.12f),71);
            Place(theatre.Find("Anesthesia"),new Vector3(1.82f,0,6.91f),-52);
            Place(theatre.Find("SurgeryTable"),new Vector3(-.73f,0,9.45f),108);
            Place(theatre.Find("SurgeryLight"),new Vector3(-1.15f,height,9.45f),-26);
            Place(theatre.Find("IVStand"),new Vector3(-1.89f,0,10.73f),-40);
            Place(theatre.Find("MayoCart"),new Vector3(1.9f,0,12.2f),-9);
            var bed=Place(floors[0].transform.Find("WardBed"),new Vector3(1.02f,0,13.94f),104);
            bed.gameObject.SetActive(true);
            var body=bed.gameObject.AddComponent<BoxCollider>();
            body.center=Vector3.up*.555f;
            body.size=new Vector3(1.07f,1.11f,2.17f);
            var teddy=pediatrics.transform.Find("Window play area/PlayTeddy");
            Place(teddy,bed.localPosition+bed.localRotation*new Vector3(-.22f,.695f,.48f),160);

            // Dim practical lights along the aisle. Only the last fixture lights the child.
            var tube=stairwell.Find("TwinLight");
            void LightBay(float z,float strength,Color color){
                var lamp=Place(tube,new Vector3(0,height-.117f,z));
                var lens=lamp.GetComponentInChildren<MeshRenderer>();
                lens.sharedMaterial=litFluorescent;
                var glow=new MaterialPropertyBlock();
                glow.SetColor("_EmissionColor",color*(FluorescentEmission*strength));
                lens.SetPropertyBlock(glow);
                if(strength<=0)return;
                var pool=lamp.gameObject.AddComponent<Light>();
                pool.type=LightType.Point;
                pool.range=4.8f;
                pool.color=color;
                pool.intensity=FluorescentIntensity*strength;
            }
            LightBay(1.6f,0,Color.black);
            LightBay(5.7f,.12f,new Color(.72f,.85f,1));
            LightBay(9.8f,0,Color.black);
            LightBay(13.9f,.09f,FluorescentWhite);
            LightBay(18,.13f,new Color(.75f,.86f,.93f));
            var spot=new GameObject("Counter spotlight").AddComponent<Light>();
            spot.transform.SetParent(hall,false);
            spot.transform.localPosition=new Vector3(-.18f,height-.24f,18);
            spot.transform.LookAt(flowerSpot+Vector3.up*.58f);
            spot.type=LightType.Spot;
            spot.spotAngle=41;
            spot.innerSpotAngle=22;
            spot.range=5.8f;
            spot.intensity=14;
            spot.color=new Color(.79f,.9f,1);
            spot.shadows=LightShadows.Soft;
            spot.shadowStrength=.72f;
            return hall.gameObject;
        }

        void FlowerWallMarks(Transform hall,float half,float end){
            var ink=sceneAssets.Own(new Material(Resources.Load<Shader>("WardTrace")));
            var props=new MaterialPropertyBlock();
            Sprite Sheet(string file){
                var tex=Resources.Load<Texture2D>("WardClutter/"+file);
                return sceneAssets.Own(Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),
                    Vector2.one*.5f,tex.width,0,SpriteMeshType.FullRect));
            }
            var marks=Sheet("WardTraces");
            var scratches=Sheet("WardScratches");
            var script=Sheet("WardScript");
            var plaster=Sheet("WardRelief");
            // Cells are numbered left to right from the top. Side 0 is the far wall.
            void Stamp(string name,Sprite sheet,int cell,int side,float along,float y,
                       float width,float height,float opacity,float roll=0){
                int columns=sheet==script?1:2, rows=sheet==plaster?1:2;
                var mark=new GameObject(name).AddComponent<SpriteRenderer>();
                mark.transform.SetParent(hall,false);
                // The lower green panel projects 9 mm beyond the plaster.
                float inset=y<1.26f?.012f:.003f;
                var pos=side==0?new Vector3(along,y,end-inset):new Vector3(side*(half-inset),y,along);
                mark.transform.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,90*side,roll));
                mark.transform.localScale=new Vector3(width,height/sheet.bounds.size.y,1);
                mark.sharedMaterial=ink;
                mark.sprite=sheet;
                props.SetVector("_Crop",new Vector4(1f/columns,1f/rows,
                    (cell%columns)/(float)columns,1-(cell/columns+1f)/rows));
                props.SetFloat("_Opacity",opacity);
                bool blood=sheet==script||sheet==marks&&(cell==0||cell==3)||sheet==scratches&&cell==2;
                props.SetFloat("_RedGain",blood?3.6f:1);
                mark.SetPropertyBlock(props);
            }

            Stamp("Counting scratches",scratches,0,1,2.9f,1.59f,.69f,.6f,.85f,-6);
            Stamp("Seepage",marks,2,-1,4.72f,3.05f,1.36f,1.24f,.45f);
            Stamp("Turning profile",plaster,1,-1,7.38f,2.09f,1.11f,1.23f,.77f,-7);
            Stamp("Finger drag",scratches,2,1,8.57f,1.74f,.47f,1.02f,.86f,12);
            Stamp("Broken circle",marks,1,1,10.75f,2.36f,.58f,.64f,.76f,-9);
            Stamp("Spatter",marks,3,-1,11.8f,.49f,1.06f,.63f,.95f);
            Stamp("First inscription",script,1,-1,13.8f,1.77f,1.47f,.39f,.93f,4);
            Stamp("Ceiling rot",scratches,3,1,15.61f,3.12f,1.72f,1.22f,.58f);
            Stamp("Watching eye",scratches,1,1,17.42f,1.63f,.59f,.55f,.82f,-4);

            Stamp("Palm",marks,0,0,-.97f,1.72f,.32f,.39f,.94f,-14);
            Stamp("Blood flecks",marks,3,0,-.71f,1.52f,.48f,.34f,.86f,9);
            Stamp("Last inscription",script,0,0,-.26f,2.14f,1.65f,.45f,.96f,-4);
            Stamp("Trapped in plaster",plaster,0,0,1.28f,2.25f,1.29f,1.39f,.84f,5);
        }
    }
}
