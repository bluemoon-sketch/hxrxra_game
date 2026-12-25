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
            }

            // The seal is a complete 5 m section of hospital wall, with its protective rails.
            // The FBX origin is the stair landing, so rotate about the panel centre instead.
            var panel=stairwell.Find("Seal 1/StairSeal(Clone)");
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
            Picture(-1,2.7f,lung);
            Picture(1,3.7f,heart);
            Picture(-1,6.35f,brain,-3);
            Picture(1,6.8f,stomach);
            Picture(-1,10.2f,heart);
            Picture(1,11.1f,brain,5);
            Picture(-1,13.4f,stomach,-6);
            Picture(1,14.2f,lung);
            // Approaching the child, both walls repeat the same checkup drawing.
            Picture(-1,17.5f,null,4);
            Picture(1,17.5f,null,-9);

            // Keep the original equipment colliders, well outside the centre sightline.
            var theatre=operatingTheatre.transform.Find("Operating field");
            Place(theatre.Find("MayoCart"),new Vector3(-1.84f,0,3.42f),12);
            Place(theatre.Find("IVStand"),new Vector3(-2,0,4.37f),57);
            Place(endoscopy.transform.Find("Recovery - East/RecoveryBed"),new Vector3(1.74f,0,5.12f),-5);
            Place(theatre.Find("Anesthesia"),new Vector3(1.82f,0,6.91f),-52);
            Place(theatre.Find("SurgeryTable"),new Vector3(-1.73f,0,9.12f),174);
            Place(theatre.Find("SurgeryLight"),new Vector3(-1.51f,height,9.05f),-26);
            Place(theatre.Find("IVStand"),new Vector3(-1.89f,0,10.73f),-40);
            Place(theatre.Find("MayoCart"),new Vector3(1.9f,0,12.62f),-9);
            var bed=Place(floors[0].transform.Find("WardBed"),new Vector3(-1.74f,0,14.67f),4);
            bed.gameObject.SetActive(true);
            var body=bed.gameObject.AddComponent<BoxCollider>();
            body.center=Vector3.up*.555f;
            body.size=new Vector3(1.07f,1.11f,2.17f);
            var teddy=pediatrics.transform.Find("Window play area/PlayTeddy");
            Place(teddy,new Vector3(-1.71f,.695f,14.34f),139);
            Place(teddy,new Vector3(1.95f,0,17.43f),-125);

            // Leave a dark bay at the table. The final light falls in front of the child's face.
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
                pool.range=5.7f;
                pool.color=color;
                pool.intensity=FluorescentIntensity*strength;
            }
            LightBay(1.6f,.32f,FluorescentWhite);
            LightBay(5.7f,.8f,new Color(.72f,.85f,1));
            LightBay(9.8f,0,Color.black);
            LightBay(13.9f,.78f,FluorescentWhite);
            LightBay(18,1.16f,new Color(.99f,.86f,.71f));
            // Keep the arms and the head turn legible beyond the player's flashlight range.
            var fill=new GameObject("Light reflected from the tiles").AddComponent<Light>();
            fill.transform.SetParent(hall,false);
            fill.transform.localPosition=new Vector3(-.55f,1.17f,17.9f);
            fill.range=3.4f;
            fill.intensity=1.65f;
            fill.color=new Color(.78f,.89f,1);
            return hall.gameObject;
        }
    }
}
