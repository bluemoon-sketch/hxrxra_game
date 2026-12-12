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
            // Two drain gurgles and a short silence before the first jet breaks the surface.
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
        const int Rings=34,Sides=64;
        Mesh surface;
        Material liquid;
        Vector3[] vertices;
        readonly Transform[] drops=new Transform[24];
        public void Build(){
            liquid=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Oxblood"};
            liquid.SetColor("_BaseColor",new Color(.415f,.014f,.039f));
            liquid.SetFloat("_Smoothness",.78f);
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
            bool settled=t>=2.65f;
            float level=Mathf.SmoothStep(.287f,.548f,t/1.76f);
            // Follow the narrow drain below the lip; a fixed disc protrudes through the pedestal.
            float widen=Mathf.InverseLerp(.287f,.411f,level);
            float lip=Mathf.InverseLerp(.411f,.49f,level);
            float width=.117f+.12f*widen+.025f*lip;
            float depth=.142f+.139f*widen+.036f*lip;
            float shift=.075f-.056f*widen-.019f*lip;
            float jet=.401f*Mathf.Exp(-47*(t-.49f)*(t-.49f))+.155f*Mathf.Exp(-32*(t-1.04f)*(t-1.04f));
            float crest=.135f*Mathf.Exp(-33*(t-.76f)*(t-.76f));
            float swell=Mathf.Clamp01(t*2)*Mathf.Clamp01((2.65f-t)/1.3f);
            float origin=.102f*Mathf.Clamp01(1-t*1.6f);
            for(int i=0;i<vertices.Length;i++){
                float r=i==0?0:((i-1)/Sides+1f)/Rings;
                float theta=(i%Sides)*(Mathf.PI*2/Sides);
                float x=width*r*Mathf.Cos(theta),z=shift+depth*r*Mathf.Sin(theta);
                float d=Mathf.Sqrt(x*x+(z-origin)*(z-origin));
                float h=level+.0014f*Mathf.Sin(55*x+21*z)*Mathf.Sin(39*z);
                if(!settled){
                    float drift=Mathf.Sin(x*51+z*43+t*15)+Mathf.Cos(z*89-x*21-t*22);
                    float wave=Mathf.Sin(d*77-t*21+Mathf.Sin(x*29+2*t)+.6f*drift);
                    float lobes=Mathf.Sin(7*theta+t*6)+.42f*Mathf.Cos(11*theta);
                    float rim=d-.112f-.26f*(t-.67f)+.017f*drift;
                    h+=jet*Mathf.Exp(-218*d*d)*(1+.17f*wave+.19f*drift);
                    h+=crest*Mathf.Exp(-1400*rim*rim)*(1+.54f*lobes);
                    h+=.013f*swell*(wave+.49f*drift)*(1-r*r);
                    x+=.04f*(h-level)*Mathf.Sin(87*z+17*t);
                }
                vertices[i]=new Vector3(x,h,z);
            }
            surface.vertices=vertices;
            surface.RecalculateBounds();surface.RecalculateNormals();
            for(int i=0;i<drops.Length;i++){
                float age=t-.33f-.013f*i;
                float speed=2.05f+.19f*(i%7);
                float height=.49f+speed*age-4.905f*age*age;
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
                float angle=i*2.4f,radius=.027f+age*(.14f+.03f*(i%5));
                drop.localPosition=new Vector3(radius*Mathf.Cos(angle),height,radius*Mathf.Sin(angle));
                drop.localScale=new Vector3(1,1+.76f*Mathf.Abs(speed-9.81f*age),1)*(.006f+.0025f*(i%4));
            }
        }
        void OnDestroy(){
            if(surface)Destroy(surface);
            if(liquid)Destroy(liquid);
        }
    }
}
