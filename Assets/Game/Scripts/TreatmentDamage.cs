using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string orthoKeyName="정형외과 열쇠";
        Transform orthoDrop;
        TreatmentDamage damagedStation;
        bool HasOrthoKey=>releasedDoors.Contains(DoorId.OrthoNorth);

        // The workstation is authored in the clinic floor's metre coordinates.
        sealed class TreatmentDamage {
            public readonly Vector3 breach=new(1.882f,1.73f,2.21f);
            readonly Transform desk,chair,cup,papers,key;
            readonly LoosePiece monitor,tower,keyboard,mouse;
            readonly Renderer display;
            readonly Light spill;
            readonly Vector3 cupStart,paperStart,keyEnd;
            readonly GameObject glint;
            readonly Texture2D plaster;
            readonly Color32[] pixels=new Color32[768*768];
            readonly SpriteRenderer decal;
            readonly MeshFilter wall;
            readonly Mesh fractured;
            readonly Material rubble;
            readonly System.Random noise=new(928417);
            readonly Transform[] chips=new Transform[38];
            readonly Vector3[] drift=new Vector3[38];
            int damage;

            public TreatmentDamage(HospitalTour tour){
                var work=tour.trialMonitor.parent.parent;
                desk=work.Find("DoctorDesk");
                chair=work.Find("OfficeSeat");
                var pc=work.Find("DoctorPC");
                display=tour.trialMonitor.GetComponent<Renderer>();
                spill=pc.Find("Monitor spill").GetComponent<Light>();
                cup=work.Find("EnamelCup");
                papers=work.Find("LabPapers");
                // Same workstation mesh split at the four disconnected shells, with individual pivots.
                var original=pc.Find("Model").GetComponent<MeshRenderer>();
                var parts=Instantiate(Resources.Load<GameObject>("TreatmentPCParts"),pc,false).transform;
                foreach(var shell in parts.GetComponentsInChildren<MeshRenderer>()){
                    shell.sharedMaterial=original.sharedMaterial;
                    shell.gameObject.layer=original.gameObject.layer;
                }
                original.enabled=false;
                var screen=parts.Find("Monitor");
                display.transform.SetParent(screen,true);
                spill.transform.SetParent(screen,true);
                pc.Find("ES memo").SetParent(screen,true);
                monitor=new LoosePiece(screen);
                tower=new LoosePiece(parts.Find("Tower"));
                keyboard=new LoosePiece(parts.Find("Keyboard"));
                mouse=new LoosePiece(parts.Find("Mouse"));
                cupStart=cup.position;
                paperStart=papers.position;
                var parent=work.parent;
                key=tour.orthoDrop=new GameObject(orthoKeyName).transform;
                key.SetParent(parent,false);
                var metal=LabelledKey(key,"OrthoKey");
                key.rotation=Quaternion.Euler(-90,-32,0);
                key.localScale*=.218f/metal.bounds.size.magnitude;
                var b=metal.bounds;
                key.position+=new Vector3(-1.18f-b.center.x,.013f-b.min.y,2.55f-b.center.z);
                keyEnd=key.position;
                glint=tour.PickupSparkle(key,metal.bounds.center+Vector3.up*.05f);
                glint.transform.localScale*=.53f;
                glint.SetActive(false);
                key.gameObject.SetActive(false);

                var assets=tour.sceneAssets;
                // Blender cut of the original chalk mesh, with a second slot for exposed concrete.
                wall=tour.floors[1].transform.Find("Ward2/Ward2_Chalk").GetComponent<MeshFilter>();
                fractured=Resources.Load<GameObject>("TreatmentFracture").GetComponentInChildren<MeshFilter>().sharedMesh;
                rubble=assets.Own(new Material(wall.GetComponent<MeshRenderer>().sharedMaterial));
                rubble.SetFloat("_Kind",2);
                rubble.SetColor("_BaseColor",new Color(.44f,.40f,.36f));
                plaster=assets.Own(new Texture2D(768,768,TextureFormat.RGBA32,true));
                decal=new GameObject("Treatment wall fracture").AddComponent<SpriteRenderer>();
                decal.transform.SetParent(parent,false);
                decal.transform.SetPositionAndRotation(breach,Quaternion.Euler(0,90,0));
                decal.sprite=assets.Own(Sprite.Create(plaster,new Rect(0,0,768,768),Vector2.one*.5f,256,0,SpriteMeshType.FullRect));
                decal.sharedMaterial=assets.Own(new Material(Resources.Load<Shader>("WardTrace")));
                decal.enabled=false;

                var stone=assets.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
                stone.color=new Color(.53f,.49f,.39f);
                var piece=Resources.Load<GameObject>("PatientEscape/Splinter");
                for(int i=0;i<chips.Length;i++){
                    var part=chips[i]=new GameObject("Plaster chip").transform;
                    part.SetParent(parent,false);
                    Instantiate(piece,part,false).GetComponentInChildren<MeshRenderer>().sharedMaterial=stone;
                    float size=Range(.016f,.064f);
                    part.localScale=new Vector3(size,size*Range(1,2.4f),size*.62f);
                    drift[i]=new Vector3(-Range(.12f,2.42f),Range(.04f,.95f),Range(-1.04f,1.3f));
                    part.gameObject.SetActive(false);
                }
            }

            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)noise.NextDouble());
            void Pigment(int x,int y,byte shade,byte alpha){
                if((uint)x>=768||(uint)y>=768)return;
                ref var p=ref pixels[y*768+x];
                if(p.a<alpha||p.a==alpha&&p.r>shade)p=new Color32(shade,shade,(byte)(shade*.89f),alpha);
            }

            void Fissure(float x,float y,float angle,int length,float width,bool branch){
                float dir=angle;
                for(int j=0;j<length;j++){
                    if(j%11==0)dir=angle+Range(-.63f,.63f);
                    float turn=dir+Range(-.4f,.4f);
                    x+=Cos(turn);y+=Sin(turn);
                    float radius=width*(1-j/(float)length)*Range(.62f,1.3f)+.32f;
                    int r=CeilToInt(radius);
                    for(int a=-r;a<=r;a++)for(int b=-r;b<=r;b++){
                        float coverage=Clamp01(radius+.55f-Sqrt(a*a+b*b));
                        if(coverage>0)Pigment((int)x+a,(int)y+b,18,(byte)(250*coverage));
                    }
                    if(branch&&j%61==37)Fissure(x,y,dir+(j%2==0?1:-1)*Range(.52f,1.04f),
                        (int)Range(36,112),radius*.41f,false);
                }
            }

            public void Crack(int stage){
                // Add branches without replacing any fracture the player already saw.
                while(damage<stage){
                    damage++;
                    int count=damage==1?9:4;
                    for(int i=0;i<count;i++){
                        float angle=2*PI*(i+Range(-.28f,.28f))/count+damage*1.37f;
                        Fissure(384,384,angle,(int)Range(80+32*damage,130+39*damage),1.2f+.4f*damage,true);
                    }
                    if(damage==2){
                        var render=wall.GetComponent<MeshRenderer>();
                        wall.sharedMesh=fractured;
                        render.sharedMaterials=new[]{render.sharedMaterial,rubble};
                    }
                }
                // Keep cracks on the plaster and out of the open sightline.
                if(damage>=2){
                    for(int y=-76;y<=76;y++)for(int x=-76;x<=76;x++){
                        if(x*x+y*y<65*65)pixels[(384+y)*768+384+x]=default;
                    }
                }
                plaster.SetPixels32(pixels);
                plaster.Apply(true,stage==11);
                decal.enabled=true;
            }

            public void Scatter(float t,int first=0,int count=38){
                for(int i=first;i<first+count;i++){
                    var part=chips[i];
                    float u=Clamp01((t-(i%7)*.012f)/(.53f+.047f*(i%6)));
                    var p=breach+drift[i]*u;
                    p.y=Lerp(breach.y,.028f,u*u)+drift[i].y*2*u*(1-u);
                    part.gameObject.SetActive(true);
                    part.SetPositionAndRotation(p,Quaternion.Euler(i*32+u*515,i*51,u*330+i*65));
                }
            }

            public void RollChair(float t){
                chair.SetPositionAndRotation(Vector3.Lerp(new Vector3(.545f,0,2.738f),new Vector3(-.37f,0,3.82f),t),
                    Quaternion.Euler(0,270-117*t,0));
            }

            // Absolute time makes the settled poses identical on reload and during playback.
            readonly struct LoosePiece {
                readonly Transform part;
                readonly Vector3 start;
                readonly Quaternion rotation;
                public LoosePiece(Transform part){
                    this.part=part;
                    start=part.position;
                    rotation=part.rotation;
                }
                public void Toss(float time,float delay,float flight,Vector3 end,Vector3 spin,Vector3 skid,float lift){
                    float t=Max(0,time-delay);
                    float u=Clamp01(t/flight);
                    float slide=Clamp01((t-flight)/.34f);
                    float hop=Sin(PI*Clamp01((t-flight)/.21f));
                    var pos=Vector3.Lerp(start,end-skid,u*(1.35f-.35f*u))+skid*(slide*(2-slide));
                    pos.y=Lerp(start.y,end.y,u*u)+lift*(4*u*(1-u)+.28f*hop);
                    var turn=spin*u;
                    turn.y=spin.y*(.88f*u+.12f*slide);
                    part.SetPositionAndRotation(pos,Quaternion.Euler(turn)*rotation);
                }
            }

            // Slide first, then pivot on the front feet. Loose items travel independently.
            public void Topple(float time){
                float push=Soft(time/.54f);
                float tilt=Soft((time-.15f)/.56f);
                float impact=Sin(PI*Clamp01((time-.71f)/.17f));
                var rot=Quaternion.AngleAxis(90*tilt-6*impact,Vector3.forward);
                var pivot=new Vector3(.935f-.64f*push,.014f+.085f*impact,2.598f);
                desk.SetPositionAndRotation(pivot+rot*Vector3.right*.41f,rot*Quaternion.Euler(0,90,0));

                void Fall(Transform part,Vector3 start,Vector3 end,float duration,float height,Vector3 spin){
                    float u=Clamp01((time-.10f)/duration);
                    var pos=Vector3.Lerp(start,end,u)+Vector3.up*(height*4*u*(1-u));
                    part.SetPositionAndRotation(pos,Quaternion.Euler(spin*u)*Quaternion.Euler(0,90,0));
                }
                if(time>=.24f){
                    display.enabled=false;
                    spill.enabled=false;
                }
                monitor.Toss(time,.07f,.75f,new(-1,.049f,2),new(0,-19,-111),new(-.14f,0,-.09f),.19f);
                tower.Toss(time,.14f,.62f,new(-.81f,.069f,3),new(90,-34,0),new(-.09f,0,.07f),.12f);
                keyboard.Toss(time,.04f,.83f,new(-1.56f,.019f,3),new(360,65,0),new(-.26f,0,.08f),.28f);
                mouse.Toss(time,.10f,.96f,new(-1.78f,.023f,2.22f),new(0,483,360),new(-.38f,0,-.04f),.38f);
                Fall(papers,paperStart,new Vector3(-1.29f,.018f,3.5f),1.08f,.28f,new Vector3(0,-134,0));
                Fall(cup,cupStart,new Vector3(-1.54f,.052f,1.81f),.86f,.34f,new Vector3(0,56,450));

                if(time<.33f)return;
                key.gameObject.SetActive(true);
                float k=Clamp01((time-.33f)/.81f);
                float bounce=Sin(PI*Clamp01((time-1.14f)/.23f));
                var flight=Vector3.Lerp(new Vector3(.57f,.89f,2.26f),keyEnd,k);
                flight.y+=1.54f*k*(1-k)+.09f*bounce;
                key.SetPositionAndRotation(flight,Quaternion.Euler(-90+720*(1-k)+35*bounce,-32+408*(1-k),0));
                glint.SetActive(time>=1.37f);
            }

            public void Restore(bool escaped){
                RollChair(1);
                Crack(escaped?11:7);
                Scatter(1);
                Topple(2);
            }
        }
    }
}
