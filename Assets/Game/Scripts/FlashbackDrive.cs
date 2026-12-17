using UnityEngine;
using UnityEngine.UI;

namespace Ponyeo {
    // All five meshes are Rodin exports. The dashboard is a separate close-up set.
    public sealed class FlashbackDrive : MonoBehaviour {
        public const float Duration=8.5f;
        const float cockpitCut=4.8f,redline=7.1f;
        const string dir="Flashback/Drive/";
        static readonly int carId=Shader.PropertyToID("_Car");
        readonly Material[] finishes=new Material[5];
        Camera view;
        Transform coupe,dash;
        AudioSource motor;
        Text speed;
        Vector3 oldPosition;
        Quaternion oldRotation;
        float oldFov,oldFar,oldNear;
        Color oldSky;
        CameraClearFlags oldFlags;
        int lastSpeed;

        public void Prepare(Camera camera){
            view=camera;
            oldPosition=view.transform.position;oldRotation=view.transform.rotation;
            oldFov=view.fieldOfView;oldFar=view.farClipPlane;oldNear=view.nearClipPlane;
            oldSky=view.backgroundColor;oldFlags=view.clearFlags;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.123f,.18f,.255f);
            view.nearClipPlane=.025f;view.farClipPlane=218;

            var shader=Resources.Load<Shader>(dir+"MountainNight");
            GameObject Source(string model,int index){
                var finish=new Material(shader);
                finish.SetTexture("_BaseMap",Resources.Load<Texture2D>(dir+model+"Finish"));
                finish.SetFloat("_Surface",index);
                finish.SetColor("_Mist",view.backgroundColor);
                finishes[index]=finish;
                return Resources.Load<GameObject>(dir+model);
            }
            Transform Place(GameObject model,int surface,Vector3 pos,float scale=1,float yaw=0){
                var item=Instantiate(model,transform,false);
                item.transform.localPosition=pos;
                item.transform.localRotation=Quaternion.Euler(0,yaw,0)*item.transform.localRotation;
                item.transform.localScale*=scale;
                item.GetComponentInChildren<Renderer>().sharedMaterial=finishes[surface];
                return item.transform;
            }
            var road=Source("Road",0);
            var bank=Source("Bank",1);
            var ridge=Source("Ridge",2);
            var rng=new System.Random(718);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            // The tree roots, rocks and undergrowth belong to the same Rodin hillside.
            // Align its low edge with the guardrail, then overlap the banks along the bend.
            void Fit(Transform item,Vector3 size){
                var axes=item.InverseTransformDirection(size);
                item.localScale=Vector3.Scale(item.localScale,new Vector3(Mathf.Abs(axes.x),Mathf.Abs(axes.y),Mathf.Abs(axes.z)));
            }
            for(int i=-3;i<18;i++){
                float z=i*30;
                Place(road,0,new Vector3(0,0,z));
                var slope=Place(ridge,2,new Vector3(0,-3,z));
                Fit(slope,new Vector3(29,2.9f,36));
                for(int sign=-1;sign<=1;sign+=2){
                    if(i%2==0){
                        float size=Range(41,65);
                        Place(ridge,2,new Vector3(sign*(size+16),-7,z),size,Range(-30,30));
                    }
                }
            }
            for(int sign=-1;sign<=1;sign+=2){
                float z=-92+Range(0,12);
                while(z<490){
                    float span=Range(13,20);
                    float depth=Range(7.4f,11.6f);
                    float height=Range(8,16);
                    float setback=5.45f+depth*.954f+Range(.1f,1.25f);
                    var trees=Place(bank,1,new Vector3(sign*setback,Range(-2.2f,-.75f),z),1,-sign*90);
                    Fit(trees,new Vector3(depth,height,span));
                    trees.Rotate(Vector3.up,Range(-6,6),Space.World);
                    z+=span*Range(1.12f,1.38f);
                }
            }
            coupe=Place(Source("Coupe",3),3,Vector3.zero);
            dash=Place(Source("Dash",4),4,Vector3.zero);
            finishes[4].SetTexture("_DialPrint",Resources.Load<Texture2D>(dir+"DialPrint"));
            finishes[4].SetTexture("_Cockpit",Resources.Load<Texture2D>(dir+"Cockpit"));
            Instruments();
            motor=gameObject.AddGameAudio(SoundBus.Ambience);
            motor.playOnAwake=false;
            motor.spatialBlend=0;
            motor.volume=.52f;
            motor.clip=Resources.Load<AudioClip>(dir+"MountainRun");
            Frame(0);
        }

        void Instruments(){
            var cluster=new GameObject("Speedometer",typeof(RectTransform),typeof(Canvas));
            var canvas=cluster.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=view;
            var face=(RectTransform)cluster.transform;
            face.SetParent(transform,false);
            face.localScale=Vector3.one*.00036f;
            face.localRotation=Quaternion.Euler(32,0,0);
            face.sizeDelta=new Vector2(300,200);
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Label(string value,int size,float y,Color ink){
                var text=new GameObject("Display",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                text.rectTransform.SetParent(face,false);
                text.rectTransform.sizeDelta=new Vector2(310,180);
                text.rectTransform.anchoredPosition=new Vector2(0,y);
                text.font=font;text.fontStyle=FontStyle.BoldAndItalic;
                text.fontSize=size;text.color=ink;text.alignment=TextAnchor.MiddleCenter;
                text.raycastTarget=false;text.text=value;
                return text;
            }
            speed=Label("",110,10,new Color(.93f,.97f,1));
            Label("km/h",28,-57,new Color(.67f,.78f,.91f)).fontStyle=FontStyle.Bold;
        }

        public void Frame(float seconds){
            float t=Mathf.Clamp(seconds,0,Duration);
            if(t>0&&!motor.isPlaying&&t<.5f&&Application.isPlaying)motor.Play();
            // Integrate a 124 to 200 km/h run, then hold speed for the insert.
            float ramp=Mathf.Min(t,redline);
            float d=(124*ramp+38*ramp*ramp/redline+200*(t-ramp))/3.6f;
            var center=transform.position+new Vector3(1.86f,0,d);
            var state=new Vector4(center.x,center.y,center.z,d);
            foreach(var finish in finishes)finish.SetVector(carId,state);
            bool inside=t>=cockpitCut;
            coupe.gameObject.SetActive(!inside);
            dash.gameObject.SetActive(inside);
            speed.transform.parent.gameObject.SetActive(inside);
            float vibration=.005f*Mathf.Sin(t*24)+.003f*Mathf.Sin(t*39);
            coupe.position=center+Vector3.up*(.006f+vibration);
            Vector3 eye,aim;
            if(!inside){
                if(t<2.5f){
                    float u=Mathf.SmoothStep(0,1,t/2.5f);
                    eye=Vector3.Lerp(new Vector3(-4.6f,4.9f,-13.5f),new Vector3(-2.8f,1.24f,-6.1f),u);
                    aim=new Vector3(.1f,1,Mathf.Lerp(2,.15f,u));
                    view.fieldOfView=Mathf.Lerp(45,38,u);
                }else{
                    float u=Mathf.SmoothStep(0,1,(t-2.5f)/2.3f);
                    eye=Vector3.Lerp(new Vector3(-4.55f,1.27f,4.8f),new Vector3(-1.85f,.56f,5.85f),u);
                    aim=new Vector3(0,.67f,.22f);
                    view.fieldOfView=34;
                }
                eye.y+=vibration*2;
            }else{
                var dial=new Vector3(-.35f,.89f,.36f);
                dash.position=center+dial;
                speed.transform.parent.position=dash.position+new Vector3(0,0,-.018f);
                float velocity=124+76*ramp/redline;
                finishes[4].SetFloat("_Kmh",velocity);
                int kmh=Mathf.RoundToInt(velocity);
                if(lastSpeed!=kmh){speed.text=kmh.ToString();lastSpeed=kmh;}
                float pan=Mathf.SmoothStep(0,1,(t-5.15f)/1.33f);
                float zoom=Mathf.SmoothStep(0,1,(t-5.65f)/2.05f);
                eye=dial+new Vector3(Mathf.Lerp(.082f,-.058f,pan),.28f-.102f*pan+vibration*.22f,-.795f);
                aim=dial+Vector3.Lerp(new Vector3(.153f,.183f,0),new Vector3(0,-.006f-.045f*(1-zoom),0),pan);
                float fov=Mathf.Lerp(32,13.5f,zoom);
                // Keep the unfinished sides of the cockpit outside the shot on ultrawide screens.
                float widthScale=Mathf.Min(1,(16f/9f)/view.aspect);
                view.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(.5f*fov*Mathf.Deg2Rad)*widthScale);
            }
            view.transform.SetPositionAndRotation(center+eye,Quaternion.LookRotation(aim-eye));
        }

        public void Release(){
            if(view){
                view.transform.SetPositionAndRotation(oldPosition,oldRotation);
                view.fieldOfView=oldFov;view.nearClipPlane=oldNear;view.farClipPlane=oldFar;
                view.backgroundColor=oldSky;view.clearFlags=oldFlags;
            }
            Destroy(gameObject);
        }
        void OnDestroy(){
            foreach(var finish in finishes)if(finish)Destroy(finish);
        }
    }
}
