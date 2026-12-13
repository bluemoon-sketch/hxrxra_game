using System.Collections;
using System.Linq;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string bowlSave=checkpoint+".bowlFilled";
        HospitalDoor secondStall;
        Transform secondToilet;
        BowlSurge pool;
        AudioSource bowlSound;
        bool BowlFilled=>pool&&pool.gameObject.activeSelf;

        void PrepareSecondStall(Transform floor){
            // Both versions of Ward1 have the men's stalls in the west room at z = 0..5.
            bool MensRoom(Transform item){
                var p=item.localPosition;
                return item.parent==floor&&p.x< -8&&p.z>0&&p.z<5;
            }
            secondStall=doors.Where(d=>d&&d.stall&&MensRoom(d.transform))
                .OrderBy(d=>d.transform.localPosition.x).ElementAtOrDefault(1);
            if(secondStall){
                var door=secondStall.transform.localPosition;
                secondToilet=floor.Cast<Transform>().Where(t=>t.name=="Toilet"&&MensRoom(t)&&
                    t.localPosition.z>door.z&&Mathf.Abs(t.localPosition.x-door.x)<secondStall.span*.5f)
                    .OrderBy(t=>(t.localPosition-door).sqrMagnitude).FirstOrDefault();
            }
            if(!secondToilet){
                secondStall=null;
                Debug.LogWarning("Missing second men's cubicle or toilet. Skipping the bowl effect.",this);
            }
        }

        void SetBowlFilled(bool filled){
            if(!secondToilet)return;
            if(filled&&!pool){
                var go=new GameObject("Second stall - blood");
                go.transform.SetParent(secondToilet,false);
                // The liquid mesh was measured at 1.5x. Inherit the fixture's actual scale.
                go.transform.localScale=Vector3.one/1.5f;
                go.transform.localPosition=Vector3.back*.12f;
                pool=go.AddComponent<BowlSurge>();
                pool.Build();
                PrepareChip();
            }
            if(!pool)return;
            pool.gameObject.SetActive(filled);
            floatingChip.SetActive(filled&&chipState==ChipState.Missing);
            if(filled)pool.Pose(3);
        }

        IEnumerator FillSecondStall(){
            SetBowlFilled(true);
            floatingChip.SetActive(false);
            if(ReadControls){PlayerPrefs.SetInt(bowlSave,1);PlayerPrefs.Save();}
            var view=player.view;
            var cam=view.transform;
            var eye=cam.position;
            var rotation=cam.rotation;
            var lamp=player.flashlight;
            float beam=lamp.intensity,wide=view.fieldOfView,fade=player.CameraFade;
            var basin=pool.transform;
            float scale=basin.lossyScale.y;
            var close=basin.TransformPoint(.115f,1.53f,-1.09f);
            var look=Quaternion.LookRotation(basin.TransformPoint(0,.67f,0)-close);
            // Soft bounce from the lid catches the wave crests in the flashlight.
            var bounce=new GameObject("Porcelain bounce").AddComponent<Light>();
            bounce.transform.position=basin.TransformPoint(-.07f,.80f,.261f);
            bounce.range=.62f*scale;bounce.color=new Color(1,.83f,.68f);
            // Two drain gurgles and a short silence before the first upwelling.
            const float lead=1.39f,duration=4.43f;
            pool.Pose(0);
            bowlSound=pool.gameObject.AddComponent<AudioSource>();
            bowlSound.playOnAwake=false;
            bowlSound.clip=Resources.Load<AudioClip>("Foley/BowlSurge");
            bowlSound.volume=.86f;
            bowlSound.Play();
            try{
                for(float t=0;t<duration;t+=Time.deltaTime){
                    float u=Mathf.SmoothStep(0,1,Mathf.Min(t/.68f,(duration-t)/.52f));
                    if(t>=lead)pool.Pose(t-lead);
                    if(t>lead+1.55f&&chipState==ChipState.Missing){
                        float rise=Mathf.SmoothStep(0,1,(t-lead-1.55f)/.45f);
                        floatingChip.transform.localPosition=chipRest-Vector3.up*(.052f*(1-rise));
                        if(!floatingChip.activeSelf)floatingChip.SetActive(true);
                    }
                    player.MirrorFade(Mathf.Lerp(fade,1,Mathf.Clamp01(u*2)));
                    cam.SetPositionAndRotation(Vector3.Lerp(eye,close,u),Quaternion.Slerp(rotation,look,u));
                    view.fieldOfView=Mathf.Lerp(wide,43,u);
                    lamp.enabled=true;
                    lamp.transform.SetPositionAndRotation(cam.position,cam.rotation);
                    lamp.intensity=Mathf.Lerp(beam,4.7f*scale*scale,u);
                    bounce.intensity=.074f*u*scale*scale;
                    yield return null;
                }
            }finally{
                Destroy(bowlSound);bowlSound=null;
                Destroy(bounce.gameObject);
                pool.Pose(3);
                floatingChip.transform.localPosition=chipRest;
                floatingChip.SetActive(chipState==ChipState.Missing);
                lamp.intensity=beam;lamp.enabled=player.lightOn;
                view.fieldOfView=wide;
                player.SetPlayerVisible(true);player.PlaceCamera(1);
            }
        }
    }

    // One continuous surface. The porcelain hides its perimeter as the level rises.
    public sealed class BowlSurge : MonoBehaviour {
        const int Rings=42,Sides=88;
        Mesh surface;
        Material liquid;
        Vector3[] vertices;
        readonly Transform[] drops=new Transform[14];
        public void Build(){
            liquid=new Material(Resources.Load<Shader>("BowlBlood")){name="Oxblood"};
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=liquid;
            surface=new Mesh{name="Bowl surface"};
            surface.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=surface;
            vertices=new Vector3[1+Sides*Rings];
            var indices=new int[3*Sides*(2*Rings-1)];
            int k=0;
            for(int r=0;r<Rings;r++){
                for(int j=0;j<Sides;j++){
                    int a=1+r*Sides+j,b=1+r*Sides+(j+1)%Sides;
                    indices[k++]=r==0?0:a-Sides;indices[k++]=b;indices[k++]=a;
                    if(r==0)continue;
                    indices[k++]=a-Sides;indices[k++]=b-Sides;indices[k++]=b;
                }
            }
            surface.vertices=vertices;surface.triangles=indices;
        }
        public void Pose(float t){
            float Pulse(float center,float spread){
                float x=(t-center)/spread;
                return Mathf.Exp(-x*x);
            }
            float level=.287f+Mathf.SmoothStep(0,.123f,t/.58f)+Mathf.SmoothStep(0,.138f,t/1.76f);
            // Follow the narrow drain below the lip; a fixed disc protrudes through the pedestal.
            float widen=Mathf.InverseLerp(.287f,.411f,level);
            float lip=Mathf.InverseLerp(.411f,.49f,level);
            float width=.117f+.12f*widen+.025f*lip;
            float depth=.142f+.139f*widen+.036f*lip;
            float shift=.075f-.056f*widen-.019f*lip;
            // Broad, overlapping boils. The centre subsides before the ring reaches the wall.
            float first=.112f*Pulse(.49f,.186f),second=.074f*Pulse(1.02f,.20f);
            float ring1=.038f*Pulse(.74f,.20f),ring2=.021f*Pulse(1.26f,.22f);
            float swell=Mathf.SmoothStep(0,1,t/.38f)*Mathf.SmoothStep(0,1,(2.65f-t)/1.55f);
            liquid.SetFloat("_Surge",swell);
            for(int i=0;i<vertices.Length;i++){
                float r=i==0?0:((i-1)/Sides+1f)/Rings;
                float theta=(i%Sides)*(Mathf.PI*2/Sides);
                float x=width*r*Mathf.Cos(theta),z=shift+depth*r*Mathf.Sin(theta);
                float h=level;
                if(swell>0){
                    float y=z-shift;
                    float d=Mathf.Sqrt(x*x+y*y+.00025f);
                    float a=(x+.028f)*(x+.028f)+.78f*(y-.015f)*(y-.015f);
                    float b=(x-.052f)*(x-.052f)+(y+.023f)*(y+.023f);
                    float front=d-.41f*(t-.41f)+.014f*Mathf.Sin(24*x+13*y+5*t);
                    float echo=front+.41f*.52f;
                    float ripple=Mathf.Sin(62*d-16*t+.55f*Mathf.Sin(28*x+4*t));
                    float cross=Mathf.Sin(36*x-21*y-9*t)*Mathf.Cos(33*y+7*t);
                    h+=first*Mathf.Exp(-4150*a*a)+second*Mathf.Exp(-6200*b*b)
                        +ring1*Mathf.Exp(-485*front*front)+ring2*Mathf.Exp(-485*echo*echo)
                        +swell*(.010f*ripple+.008f*cross)*(1-r*r);
                }
                vertices[i]=new Vector3(x,h,z);
            }
            surface.vertices=vertices;
            surface.RecalculateBounds();surface.RecalculateNormals();
            for(int i=0;i<drops.Length;i++){
                float age=t-.33f-.013f*i;
                float speed=1.55f+.14f*(i%6);
                float height=.466f+speed*age-4.905f*age*age;
                if(age<0||height<level){
                    if(drops[i])drops[i].gameObject.SetActive(false);
                    continue;
                }
                if(!drops[i]){
                    var bead=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bead.GetComponent<Collider>().enabled=false;
                    bead.GetComponent<Renderer>().sharedMaterial=liquid;
                    drops[i]=bead.transform;drops[i].SetParent(transform,false);
                }
                var drop=drops[i];drop.gameObject.SetActive(true);
                float angle=i*2.4f,radius=.032f+age*(.19f+.039f*(i%5));
                drop.localPosition=new Vector3(radius*Mathf.Cos(angle),height,radius*Mathf.Sin(angle));
                drop.localScale=new Vector3(1,1+.18f*Mathf.Abs(speed-9.81f*age),1)*(.008f+.003f*(i%4));
            }
        }
        void OnDestroy(){
            if(surface)Destroy(surface);
            if(liquid)Destroy(liquid);
        }
    }
}
