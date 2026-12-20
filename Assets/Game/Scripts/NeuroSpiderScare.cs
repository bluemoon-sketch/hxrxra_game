using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A single, scripted attack. Never change the rig or the Throat morph used in Orthopedics.
    internal sealed class NeuroSpiderScare : System.IDisposable {
        internal const float Duration=3.72f;
        const float Contact=1.93f, ClimbStart=2.34f, PullSeconds=.205f, Stride=.39f;
        static readonly Vector3 up=Vector3.up;
        static readonly Vector3 lips=new(-.0577f,.0732f,.149f);
        static readonly Quaternion faceFrame=Quaternion.LookRotation(new Vector3(-.48f,.43f,.81f),up);
        readonly Transform actor,skull,webRoot;
        readonly HororaTumble.Limb armL,armR;
        readonly HororaTumble defender;
        readonly HororaPlayer hero;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh mask;
        readonly Material teeth,silk;
        readonly SilkLayer cable;
        readonly AudioSource voice;
        readonly AudioClip grab,swish,impact,lift;
        readonly Vector3 start,axis,side,anchor,hole;
        readonly float lens,power,flank,range;
        float previous=-1;
        internal Vector3 Focus { get; private set; }

        internal NeuroSpiderScare(Transform monster,HororaPlayer player,AudioSource audio,Vector3 breach){
            hole=breach;
            actor=monster;hero=player;voice=audio;
            lens=hero.view.fieldOfView;power=hero.flashlight.intensity;range=hero.flashlight.range;
            start=hero.transform.position;
            var delta=Vector3.ProjectOnPlane(hole-start,up);
            axis=delta.sqrMagnitude>.16f?delta.normalized:Vector3.forward;
            side=Vector3.Cross(up,axis);
            // Keep the camera on the open side of the aisle.
            float Room(float sign){
                var dir=side*sign-axis*.22f;
                return Physics.SphereCast(start+up*1.42f,.13f,dir,out var hit,2.25f,1,QueryTriggerInteraction.Ignore)?hit.distance:2.25f;
            }
            flank=Room(1)>=Room(-1)?1:-1;
            anchor=hole+axis*Clamp(1.32f-delta.magnitude,-.32f,.65f);
            hero.PrepareForBite();
            hero.transform.rotation=Quaternion.LookRotation(axis);
            hero.yaw=hero.transform.eulerAngles.y;
            hero.SetPlayerVisible(false);
            defender=new HororaTumble(hero);
            var anim=actor.GetComponent<Animation>();
            anim.cullingType=AnimationCullingType.AlwaysAnimate;
            anim.Play("Idle");
            actor.localScale=Vector3.one*.90f;
            skull=actor.Find("Hip/Chest/Neck/Head");
            var left=skull.parent.parent.Find("ArmL");
            var right=skull.parent.parent.Find("ArmR");
            HororaTumble.Limb Arm(Transform a)=>new(a,a.GetChild(0),a.GetChild(0).GetChild(0));
            armL=Arm(left);armR=Arm(right);
            skin=actor.GetComponent<SkinnedMeshRenderer>();
            mask=Object.Instantiate(skin.sharedMesh);
            ShapeJaw(mask,System.Array.IndexOf(skin.bones,skull));
            skin.sharedMesh=mask;
            teeth=new Material(Resources.Load<Shader>("SpiderThroat")){
                mainTexture=Resources.Load<Texture2D>("SpiderFangs")
            };
            skin.sharedMaterials=new[]{skin.sharedMaterial,teeth};
            silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            webRoot=new GameObject("Neurology thread").transform;
            cable=new SilkLayer(webRoot,silk,"Suspension silk");
            grab=Resources.Load<AudioClip>("WardAudio/SpiderClamp");
            swish=Resources.Load<AudioClip>("Foley/KickAirA");
            impact=Resources.Load<AudioClip>("Foley/KickHitA");
            lift=Resources.Load<AudioClip>("WardAudio/SpiderLift");
        }

        static void ShapeJaw(Mesh mesh,int bone){
            // Fit the opening in head-local coordinates. The lips, chin and lower cheeks
            // move together, with zero displacement at the nose, ears and neck.
            var toFace=Matrix4x4.TRS(lips,faceFrame,Vector3.one).inverse*mesh.bindposes[bone];
            var toMesh=toFace.inverse;
            var vertices=mesh.vertices;
            var delta=new Vector3[vertices.Length];
            var uv=new Vector3[vertices.Length];
            for(int i=0;i<vertices.Length;i++){
                var p=toFace.MultiplyPoint3x4(vertices[i]);
                if(Abs(p.x)>.118f||Abs(p.y)>.105f||p.z<-.095f||p.z>.055f){
                    uv[i]=new Vector3(0,0,-3);
                    continue;
                }
                float y=p.y-.14f*p.x;
                float front=SmoothStep(0,1,InverseLerp(-.078f,-.033f,p.z));
                float cheek=SmoothStep(0,1,InverseLerp(.09f,.028f,Abs(p.x)));
                float drop=SmoothStep(0,1,InverseLerp(.009f,-.009f,y))*front*cheek;
                var shift=new Vector3(.39f*p.x,-.068f,-.022f)*drop;
                delta[i]=toMesh.MultiplyVector(shift);
                uv[i]=new Vector3((p.x+shift.x-.006f)/.057f,(y+shift.y+.033f)/.046f,front);
            }
            mesh.SetUVs(2,uv);
            mesh.AddBlendShapeFrame("Scream",100,delta,null,null);
        }

        internal void Tick(float t){
            bool Beat(float at)=>previous<at&&t>=at;
            if(Beat(.78f))voice.PlayOneShot(grab,.5f);
            if(Beat(Contact-.166f))voice.PlayOneShot(swish,.52f);
            if(Beat(Contact)){
                voice.PlayOneShot(impact,.91f);
                actor.GetComponent<Animation>().CrossFade("HitHeavy",.06f);
            }
            if(Beat(ClimbStart)){
                var anim=actor.GetComponent<Animation>();
                anim.CrossFade("Idle",.16f);
                voice.PlayOneShot(lift,.74f);
            }
            previous=t;
        }

        internal void Pose(float t){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float press=E(.73f,.92f)*(1-E(1.77f,Contact));
            float push=E(1.04f,1.29f)*(1-E(1.31f,1.48f))+.86f*E(1.48f,1.78f)*(1-E(1.81f,Contact));
            float kick=E(1.77f,Contact)*(1-E(1.995f,2.25f));
            float gaze=E(2.18f,3.02f);
            defender.RepelSpider(t,press,push,kick,gaze);
            float shiver=Sin(36*t)*press;
            float recoil=E(Contact,ClimbStart);
            float step=Max(0,(t-ClimbStart)/PullSeconds);
            float pull=Floor(step)+SmoothStep(0,1,Repeat(step,1));
            float rise=Stride*pull;
            float sway=Sin(PI*step);
            var face=start+up*(1.52f-.22f*press-.39f*kick+.023f*shiver)+
                axis*(.64f+.37f*E(.38f,.74f)-.73f*E(.74f,.91f)+.18f*push+.65f*kick)+side*(.046f*shiver+.065f*kick);
            var hang=anchor-up*1.86f+axis*.14f;
            face=Vector3.Lerp(face,hang,recoil)+up*(rise+.46f*Sin(PI*recoil))+
                side*(.15f*Sin(PI*recoil)+.041f*sway);
            float scream=(.32f+.68f*E(0,.092f))*(1-.69f*E(.56f,.76f)+.58f*E(.79f,.93f))*(1-E(Contact,2.17f));
            float gape=Clamp01(scream*(.96f+.04f*Sin(47*t)));
            skin.SetBlendShapeWeight(mask.blendShapeCount-1,100*gape);
            teeth.SetFloat("_Open",gape);
            // Retreat head-down. Only the shoulders rock as each arm takes the load.
            var inverted=Quaternion.LookRotation(-axis,-up);
            actor.rotation=inverted*Quaternion.Euler(-8-13*press+9*recoil,-7*sway,4*shiver+4*sway);
            // The imported head is tilted in bind pose. Align the face itself with the lens.
            var facing=inverted*Quaternion.Euler(6*press-15*recoil,
                -7*shiver-5*sway,3*Sin(t*35)*scream+4*sway);
            skull.rotation=facing*Quaternion.Inverse(faceFrame);
            actor.position+=face-skull.TransformPoint(lips);
            float reach=E(2.04f,ClimbStart);
            var line=anchor-axis*.115f+side*(flank*.14f);
            cable.Begin();
            var top=line+up*2.97f;
            var bottom=Vector3.Lerp(skull.parent.parent.position,line+up*(face.y-line.y+.055f),reach);
            var tint=new Color(.64f,.70f,.68f,.84f*(1-E(3.27f,3.62f)));
            cable.Line(top,bottom,.014f,tint);
            for(int i=-1;i<=1;i+=2){
                var wisp=side*(.011f*i);
                cable.Thread(top+wisp*3,bottom+wisp,.023f,.004f,tint);
            }
            // Alternate anchor hands. During each pull the planted hand stays at the
            // same height on the thread while the other reaches up to the next grip.
            void Grip(HororaTumble.Limb limb,int sign){
                float phase=Repeat(step+(sign>0?1:0),2);
                float level=.27f+Stride*SmoothStep(0,1,Abs(phase-1));
                var goal=line+up*(face.y-line.y+level)+side*(.022f*sign);
                var palm=start+axis*.055f+up*(1.30f+.07f*sign)+side*.21f*sign;
                var target=Vector3.Lerp(palm,goal,reach);
                var pole=side*sign+axis*.45f;
                limb.Reach(actor,actor.InverseTransformPoint(target),actor.InverseTransformDirection(pole),
                    Max(press,reach));
            }
            Grip(armL,-1);Grip(armR,1);
            cable.Submit();

            float widen=E(.38f,.71f),follow=E(2.22f,3.14f);
            float jolt=Exp(-13*Max(0,t-Contact))*E(Contact-.025f,Contact)+.53f*Exp(-14*Max(0,t-.9f))*E(.86f,.9f);
            var cam=hero.view;
            var lamp=hero.flashlight;
            lamp.enabled=true;
            hero.SetPlayerVisible(t>.54f);
            var close=face-axis*(.32f+.012f*Sin(51*t))+up*.006f;
            var wide=start+axis*.035f+side*flank*1.91f+up*(1.48f-.20f*E(1.41f,Contact));
            var eye=Vector3.Lerp(close,wide,widen);
            eye=Vector3.Lerp(eye,start+up*1.43f+side*flank*.64f-axis*.76f,follow);
            eye+=up*(.059f*jolt*Sin(76*t))+side*(.006f*Sin(53*t)*scream+.04f*jolt*Cos(79*t));
            var mid=start+axis*(.58f-.22f*press)+up*(1.46f-.22f*E(.74f,.98f));
            var center=Vector3.Lerp(face,mid,widen*(1-recoil*.92f));
            center=Vector3.Lerp(center,hole+up*.29f,E(2.96f,3.51f));
            Focus=face;
            float shock=1-E(.065f,.37f)+.77f*E(.475f,.515f)*(1-E(.55f,.79f));
            var aim=Quaternion.LookRotation(center-eye)*Quaternion.Euler(1.65f*shock*Cos(82*t),2*shock*Sin(67*t),
                5*shock*Sin(53*t-.5f)+2*scream*Sin(t*43)+6*jolt*Cos(57*t));
            cam.transform.SetPositionAndRotation(eye,aim);
            lamp.transform.SetPositionAndRotation(eye,aim);
            cam.fieldOfView=Lerp(32,56,widen)+6*jolt-6*E(2.2f,2.7f)+(lens-50)*follow;
            lamp.intensity=Lerp(.215f,power,widen);
            // The light falls off inside the unlit shaft before the rig is removed.
            if(t>3.26f)lamp.range=Lerp(range,3.44f,E(3.26f,3.65f));
        }
        public void Dispose(){
            cable.Dispose();
            Object.Destroy(webRoot.gameObject);
            Object.Destroy(silk);
            Object.Destroy(teeth);
            Object.Destroy(mask);
        }
    }
}
